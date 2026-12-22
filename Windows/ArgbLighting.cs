using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MPAD;

sealed class ArgbLighting(Ble ble)
{
    enum Mode : byte { Off, Fixed, Rainbow, Breathing }
    const int MaxLeds=144;
    const int MaxBrightness=40;
    sealed record Settings(byte Mode=0,byte Count=1,byte Brightness=20,uint Rgb=0xFFB410);
    static readonly string Pathname=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MPAD","argb-lighting.json");
    Settings? desired=Load();
    bool connected,sending;
    int connectionVersion;
    string feedback="Éclairage éteint au démarrage";
    TextBlock? status;

    public void Connection(bool value)
    {
        connected=value;
        ++connectionVersion;
        if(!connected) Show("Ruban · M’PAD déconnecté");
        else if(desired!=null) _=Sync();
        else Show("Choisis un mode et applique les réglages.");
    }

    async Task Sync()
    {
        if(!connected || sending || desired is not { } config) return;
        int version=connectionVersion;
        sending=true;
        try {
            Show("Envoi des réglages au M’PAD…");
            var rgb=config.Rgb;
            byte output=(byte)(config.Mode==0?0:Math.Max(1,(config.Brightness*MaxBrightness+50)/100));
            bool? accepted=await ble.SendLighting(config.Mode,config.Count,output,
                (byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
            if(version==connectionVersion && desired==config)
                Show(accepted switch {
                    true=>"Réglages reçus par le M’PAD",
                    false when config.Mode==(byte)Mode.Breathing=>"Mode Respiration refusé. Vérifie la version du firmware du M’PAD.",
                    false=>"Le contrôleur du ruban est indisponible sur le M’PAD",
                    _=>"Aucune réponse du firmware pour l’éclairage. Vérifie sa version et la connexion."
                });
        } finally {
            sending=false;
            if(connected && (version!=connectionVersion || config!=desired)) _=Sync();
        }
    }

    public UIElement BuildSettings()
    {
        var config=desired??new Settings();
        var panel=new StackPanel { MaxWidth=550,HorizontalAlignment=HorizontalAlignment.Left };
        var intro=Studio.Label("Ruban WS2812B 5 V · données sur GPIO6",14,Studio.Pale);
        intro.Margin=new Thickness(0,0,0,16);
        panel.Children.Add(intro);
        void Add(string name,FrameworkElement control) {
            var label=Studio.Label(name,13,Studio.Text,true);
            label.Margin=new Thickness(0,0,0,5);
            panel.Children.Add(label);
            control.Margin=new Thickness(0,0,0,14);
            panel.Children.Add(control);
        }
        var mode=new ComboBox {ItemsSource=new[]{"Éteint","Couleur fixe","Arc-en-ciel","Respiration lente"},SelectedIndex=config.Mode};
        var count=new TextBox {Text=config.Count.ToString(CultureInfo.InvariantCulture),MaxLength=3};
        var brightness=new Slider {
            Minimum=1,Maximum=100,Value=config.Brightness,TickFrequency=1,IsSnapToTickEnabled=true,
            IsMoveToPointEnabled=true
        };
        AutomationProperties.SetName(brightness,"Luminosité du ruban");
        var level=new DockPanel();
        var percent=Studio.Mono($"{config.Brightness} %",13);
        percent.Width=54;
        DockPanel.SetDock(percent,Dock.Right);
        level.Children.Add(percent);
        level.Children.Add(brightness);
        brightness.ValueChanged+=(_,_)=>percent.Text=$"{(int)brightness.Value} %";
        Add("Mode",mode);
        Add("Nombre de LED (1 à 144)",count);
        Add("Luminosité",level);
        var limit=Studio.Label("100 % sur le curseur = 40 % sur le ruban",12,Studio.Pale);
        limit.Margin=new Thickness(0,-8,0,16);
        panel.Children.Add(limit);
        var picker=BuildColorPicker(config.Rgb,()=>{
            if(mode.SelectedIndex!=(int)Mode.Breathing) mode.SelectedIndex=(int)Mode.Fixed;
        },out var rgb);
        Add("Couleur du ruban",picker);
        panel.Children.Add(Studio.Button("Appliquer",()=>{
            if(!byte.TryParse(count.Text,NumberStyles.None,CultureInfo.InvariantCulture,out byte n) || n is <1 or >MaxLeds) {
                Show("Indique un nombre de LED entre 1 et 144.");
                return;
            }
            if(!TryColor(rgb.Text,out uint color)) {
                Show("Saisis une couleur au format #RRGGBB.");
                return;
            }
            var next=new Settings((byte)mode.SelectedIndex,n,(byte)brightness.Value,color);
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Pathname)!);
                File.WriteAllText(Pathname+".tmp",JsonSerializer.Serialize(next));
                File.Move(Pathname+".tmp",Pathname,true);
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                Show("Impossible d’enregistrer le réglage du ruban.");
                return;
            }
            desired=next;
            if(connected) _=Sync();
            else Show("Réglages enregistrés. Ils seront envoyés à la reconnexion du M’PAD.");
        },Studio.Signal));
        status=Studio.Label(feedback,13,Studio.Pale);
        status.TextWrapping=TextWrapping.Wrap;
        status.Margin=new Thickness(0,11,0,0);
        panel.Children.Add(status);
        return panel;
    }

    static FrameworkElement BuildColorPicker(uint initial,Action selectFixedMode,out TextBox hexInput)
    {
        var wheel=new LedColorWheel {Margin=new Thickness(0,0,14,0),VerticalAlignment=VerticalAlignment.Top};
        var preview=new Border {Height=53,CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),
            BorderBrush=Studio.Edge,Margin=new Thickness(0,4,0,10)};
        AutomationProperties.SetName(preview,"Aperçu de la couleur");
        var hex=new TextBox {Text=$"#{initial:X6}",MaxLength=7,FontFamily=new FontFamily("Consolas"),
            Padding=new Thickness(6,4,6,4)};
        AutomationProperties.SetName(hex,"Couleur hexadécimale");
        hexInput=hex;
        var value=new Slider {Minimum=0,Maximum=1,SmallChange=0.01,LargeChange=0.1,IsMoveToPointEnabled=true};
        AutomationProperties.SetName(value,"Clarté de la couleur");
        var ramp=new Border {Height=5,CornerRadius=new CornerRadius(2),Margin=new Thickness(3,5,3,1)};
        bool updating=false;

        void Preview(Color color) {
            preview.Background=new SolidColorBrush(color);
            ramp.Background=new LinearGradientBrush(Colors.Black,wheel.ColorAt(1),0);
        }
        void LoadColor(uint rgb) {
            var color=Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
            updating=true;
            wheel.SetColor(color);
            value.Value=Math.Max(color.R,Math.Max(color.G,color.B))/255.0;
            Preview(color);
            updating=false;
        }
        void UpdateFromWheel() {
            if(updating) return;
            updating=true;
            var color=wheel.ColorAt(value.Value);
            hex.Text=$"#{color.R:X2}{color.G:X2}{color.B:X2}";
            Preview(color);
            selectFixedMode();
            updating=false;
        }
        LoadColor(initial);
        wheel.SelectionChanged+=()=>{
            if(value.Value==0) value.Value=1;
            else UpdateFromWheel();
        };
        value.ValueChanged+=(_,_)=>UpdateFromWheel();
        hex.TextChanged+=(_,_)=>{
            if(updating || !TryColor(hex.Text,out uint rgb)) return;
            LoadColor(rgb);
            selectFixedMode();
        };

        var controls=new StackPanel {Width=152,VerticalAlignment=VerticalAlignment.Center};
        controls.Children.Add(preview);
        controls.Children.Add(Studio.Label("Clarté de la couleur",12,Studio.Pale));
        controls.Children.Add(ramp);
        controls.Children.Add(value);
        var hexLabel=Studio.Label("Code HEX",12,Studio.Pale);
        hexLabel.Margin=new Thickness(0,8,0,4);
        controls.Children.Add(hexLabel);
        controls.Children.Add(hex);
        var controlsRow=new StackPanel {Orientation=Orientation.Horizontal};
        controlsRow.Children.Add(wheel);
        controlsRow.Children.Add(controls);

        var presets=new WrapPanel {Margin=new Thickness(3,5,0,0)};
        foreach(var (label,code) in new[]{("Ambre","#FFB410"),("Rouge","#FF4646"),("Vert","#43EF91"),
            ("Cyan","#42DEFF"),("Bleu","#3F95FF"),("Violet","#B75DFF"),("Blanc","#FFFFFF")}) {
            var button=Studio.Button("",()=>{
                hex.Text=code;
                selectFixedMode();
            },Studio.Ink(code),radius:12);
            button.Width=24;
            button.Height=24;
            button.Padding=new Thickness(0);
            button.Margin=new Thickness(0,0,10,5);
            button.ToolTip=label;
            AutomationProperties.SetName(button,label);
            presets.Children.Add(button);
        }
        var picker=new StackPanel();
        picker.Children.Add(controlsRow);
        picker.Children.Add(presets);
        return Studio.Panel(picker,12);
    }

    static bool TryColor(string input,out uint value)
    {
        string hex=input.Trim().TrimStart('#');
        value=0;
        return hex.Length==6 && uint.TryParse(hex,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out value);
    }

    void Show(string value)
    {
        feedback=value;
        if(status!=null) status.Text=value;
    }

    static Settings? Load()
    {
        try {
            var settings=JsonSerializer.Deserialize<Settings>(File.ReadAllText(Pathname));
            if(settings is not {Mode:<=(byte)Mode.Breathing,Count:>=1 and <=MaxLeds,Brightness:<=100,Rgb:<=0xFFFFFF}) return null;
            return settings.Brightness==0?settings with {Mode=0,Brightness=1}:settings;
        } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }
}
