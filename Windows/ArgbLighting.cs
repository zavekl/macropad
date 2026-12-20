using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace MPAD;

sealed class ArgbLighting(Ble ble)
{
    const int MaxLeds=144;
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
            bool? accepted=await ble.SendLighting(config.Mode,config.Count,config.Brightness,
                (byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
            if(version==connectionVersion && desired==config)
                Show(accepted switch {
                    true=>"Réglages reçus par le M’PAD",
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
        var mode=new ComboBox {ItemsSource=new[]{"Éteint","Couleur fixe","Arc-en-ciel"},SelectedIndex=config.Mode};
        var count=new TextBox {Text=config.Count.ToString(CultureInfo.InvariantCulture),MaxLength=3};
        var brightness=new Slider {
            Minimum=0,Maximum=100,Value=config.Brightness,TickFrequency=1,IsSnapToTickEnabled=true
        };
        var level=new DockPanel();
        var percent=Studio.Mono($"{config.Brightness} %",13);
        percent.Width=54;
        DockPanel.SetDock(percent,Dock.Right);
        level.Children.Add(percent);
        level.Children.Add(brightness);
        brightness.ValueChanged+=(_,_)=>percent.Text=$"{(int)brightness.Value} %";
        var rgb=new TextBox { Text=$"#{config.Rgb:X6}", MaxLength=7 };
        Add("Mode",mode);
        Add("Nombre de LED (1 à 144)",count);
        Add("Luminosité",level);
        Add("Couleur fixe (RVB)",rgb);
        var colors=new WrapPanel {Margin=new Thickness(0,0,0,16)};
        foreach(var (preset,hex) in new[]{("Ambre","#FFB410"),("Bleu","#3F95FF"),("Violet","#B75DFF"),("Blanc","#FFFFFF")}) {
            var swatch=Studio.Button(preset,()=>{rgb.Text=hex;mode.SelectedIndex=1;},Studio.Ink(hex),Studio.Background);
            swatch.Margin=new Thickness(0,0,7,5);
            colors.Children.Add(swatch);
        }
        panel.Children.Add(colors);
        panel.Children.Add(Studio.Button("Appliquer",()=>{
            if(!byte.TryParse(count.Text,NumberStyles.None,CultureInfo.InvariantCulture,out byte n) || n is <1 or >MaxLeds) {
                Show("Indique un nombre de LED entre 1 et 144.");
                return;
            }
            string hex=rgb.Text.Trim().TrimStart('#');
            if(hex.Length!=6 || !uint.TryParse(hex,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out uint color)) {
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

    void Show(string value)
    {
        feedback=value;
        if(status!=null) status.Text=value;
    }

    static Settings? Load()
    {
        try {
            var settings=JsonSerializer.Deserialize<Settings>(File.ReadAllText(Pathname));
            return settings is {Mode:<=2,Count:>=1 and <=MaxLeds,Brightness:<=100,Rgb:<=0xFFFFFF}?settings:null;
        } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }
}
