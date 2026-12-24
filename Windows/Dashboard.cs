using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using static MPAD.Studio;

namespace MPAD;

public sealed class Dashboard : Window
{
    readonly string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAD", "macros.json");
    readonly Dictionary<string, string> scripts = new()
    {
        ["B1"]="open:discord://-/channels/@me", ["B2"]="open:https://www.youtube.com/",
        ["B3"]="open:deezer:", ["B4"]="open:chrome.exe", ["B5"]="open:explorer.exe", ["B6"]="key:Win+D",
        ["E1-"]="volume-", ["E1+"]="volume+", ["E1P"]="mute",
        ["E2-"]="previous", ["E2+"]="next", ["E2P"]="play",
        ["E3-"]="audio-", ["E3+"]="audio+", ["E3P"]="key:Ctrl+0"
    };
    readonly Dictionary<string, TextBlock> summaries = new();
    readonly Dictionary<string, Button> controls = new();
    readonly Dictionary<Button, (Brush Fill, Brush Edge, int Version)> pulses = new();
    static readonly (string Suffix, string Caption)[] EncoderGestures =
        { ("-","Rotation gauche"), ("+","Rotation droite"), ("P","Appui") };
    readonly Ble ble = new();
    readonly TouchPanel touchPanel;
    readonly Forms.NotifyIcon tray;
    readonly System.Drawing.Icon trayIcon;
    readonly Channel<(string Control, string Script)> queue = Channel.CreateBounded<(string, string)>(
        new BoundedChannelOptions(256) { SingleReader = true, FullMode = BoundedChannelFullMode.DropWrite });
    readonly TextBlock status = Label("Recherche Bluetooth…", 13, Pale);
    readonly TextBlock indicator = Label("●", 11, Blue);
    readonly TextBlock padActionTitle = Mono("DERNIÈRE ACTION",12,Blue);
    readonly TextBlock padGesture = Mono("–",38,BlueLight);
    readonly TextBlock padAction = Label("En attente", 19, Text, true);
    bool exiting, enabled = true, editing;
    readonly ContentControl mainView=new();
    UIElement? consoleView, settingsView;
    string settingsSection="Général";
    Action<string>? selectSettingsSection;

    public Dashboard()
    {
        touchPanel = new TouchPanel(this,ble,()=>ShowSettings("Écran tactile"),()=>enabled&&!editing);
        Title = "M’PAD";
        Width = 1240;
        Height = 870;
        MinWidth = 920;
        MinHeight = 660;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Load();
        Frame(this, Build(), true);

        using (var stream = Application.GetResourceStream(LogoUri).Stream)
        using (var icon = new System.Drawing.Icon(stream, 32, 32))
            trayIcon = (System.Drawing.Icon)icon.Clone();
        tray = new Forms.NotifyIcon { Icon = trayIcon, Text = "M’PAD — Bluetooth", Visible = true };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Ouvrir M’PAD", null, (_, _) => Dispatcher.Invoke(Open));
        var macros = new Forms.ToolStripMenuItem("Macros actives") { Checked = true, CheckOnClick = true };
        macros.CheckedChanged += (_, _) => enabled = macros.Checked;
        menu.Items.Add(macros);
        var startup = new Forms.ToolStripMenuItem("Démarrer avec Windows") { Checked = IsStartup(), CheckOnClick = true };
        startup.CheckedChanged += (_, _) => SetStartupSafely(startup.Checked);
        menu.Opening += (_, _) => startup.Checked = IsStartup();
        menu.Items.Add(startup);
        menu.Items.Add("Quitter", null, (_, _) => Dispatcher.Invoke(Exit));
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => Dispatcher.Invoke(Open);
        Closing += (_, e) => { if (!exiting) { e.Cancel = true; Hide(); } };
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) Hide(); };

        ble.Status += message => Dispatcher.BeginInvoke(() => UpdateConnection(message));
        ble.Packet += Packet;
        ble.Start();
        _ = RunMacros();
    }

    UIElement Build()
    {
        var root = new DockPanel { Margin = new Thickness(28, 16, 28, 18) };
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 21) };
        var settings = Button("Paramètres", ()=>ShowSettings(settingsSection), Background);
        settings.Padding = new Thickness(15,9,15,9);
        settings.Margin = new Thickness(12,0,0,0);
        var tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(tools, Dock.Right);
        var connection = new DockPanel();
        indicator.Margin = new Thickness(0, 0, 8, 0);
        indicator.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(indicator,Dock.Left);
        status.TextWrapping = TextWrapping.Wrap;
        status.MaxWidth = 210;
        connection.Children.Add(indicator);
        connection.Children.Add(status);
        tools.Children.Add(new Border
        {
            Child = connection, Background = Ink("#102235"), BorderBrush = Ink("#2B475D"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(11,7,11,7),
            VerticalAlignment = VerticalAlignment.Center
        });
        var console=Button("Console",()=>{touchPanel.LeaveSettings();mainView.Content=consoleView;},Background);
        console.Margin=new Thickness(12,0,0,0);
        tools.Children.Add(console);
        tools.Children.Add(settings);
        header.Children.Add(tools);
        var heading=Label("Console M’PAD",41,Gradient("#F5FBFF","#A6D4FF",90),true);
        heading.FontFamily=new FontFamily("Bahnschrift, Segoe UI");
        header.Children.Add(heading);
        DockPanel.SetDock(header,Dock.Top);
        root.Children.Add(header);
        root.Children.Add(mainView);
        var consoleContent=new StackPanel();

        var padCard = Panel(BuildDevice(),0);
        padCard.Background = new RadialGradientBrush(Color.FromRgb(28,38,66),Color.FromRgb(11,17,32))
        {
            Center=new Point(.5,.52), GradientOrigin=new Point(.5,.52), RadiusX=.64, RadiusY=.85
        };
        padCard.ClipToBounds = true;
        consoleContent.Children.Add(padCard);
        consoleContent.Children.Add(BuildControls());
        consoleView=new ScrollViewer { Content=consoleContent, VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        mainView.Content=consoleView;
        return root;
    }

    UIElement BuildControls()
    {
        var row = new Grid { Margin = new Thickness(0,16,0,0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35,GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1,GridUnitType.Star) });
        row.Children.Add(BuildSwitches());
        var encoders = BuildEncoders();
        Grid.SetColumn(encoders,2);
        row.Children.Add(encoders);
        return row;
    }

    UIElement BuildSwitches()
    {
        var panel = new StackPanel();
        panel.Children.Add(Label("Switchs",22,Text,true));
        var grid = new System.Windows.Controls.Primitives.UniformGrid
        {
            Columns=2, Rows=3, Margin=new Thickness(0,12,0,0)
        };
        for (int i=1;i<=6;i++)
        {
            var row=new DockPanel();
            var number=Mono($"B{i}",14,Blue);
            number.Margin=new Thickness(0,0,10,0);
            number.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(number,Dock.Left);
            row.Children.Add(number);
            row.Children.Add(AssignmentSummary($"B{i}"));
            var readout=SummaryTile(row);
            readout.Margin=new Thickness(i%2==0?4:0,0,i%2==0?0:4,8);
            grid.Children.Add(readout);
        }
        panel.Children.Add(grid);
        return Panel(panel,18);
    }

    Viewbox BuildDevice()
    {
        var pad = new Canvas { Width = 750, Height = 408, ClipToBounds = true };
        Add(new DeviceScene(),0,0,750,408);
        var keyFill = Gradient("#314967","#142136",100);
        var knobFill = Gradient("#41607C","#142134",119);
        Add(padActionTitle,89,108,177,20);
        Add(padGesture,88,139,177,50);
        padAction.TextWrapping = TextWrapping.Wrap;
        padAction.TextTrimming = TextTrimming.CharacterEllipsis;
        padAction.LineHeight = 24;
        Add(padAction,89,199,177,102);

        for (int i=0;i<6;i++)
        {
            string key = "B" + (i+1);
            var bounds = DeviceScene.Key(i);
            var button=Button("",()=>Edit(key),keyFill,Text,11);
            button.Padding=new Thickness(7,0,7,0);
            button.BorderBrush=Gradient("#6383A4","#22384F",90);
            controls[key]=button;
            UpdateKeycap(key);
            Add(button,bounds.X,bounds.Y,bounds.Width,bounds.Height);
        }
        for (int i=0;i<3;i++)
        {
            int encoder=i+1;
            var center=DeviceScene.Dial(i);
            var knob=Button("E"+encoder,()=>EditEncoder(encoder),knobFill,BlueLight,29);
            knob.Padding=new Thickness(0);
            knob.FontFamily=new FontFamily("Consolas");
            knob.FontSize=14;
            knob.BorderBrush=Gradient("#85A1BB","#1B293D",100);
            knob.ToolTip=$"Configurer l’encodeur {encoder}";
            AutomationProperties.SetName(knob,knob.ToolTip.ToString());
            controls["E"+encoder]=knob;
            Add(knob,center.X-29,center.Y-30,58,58);
        }
        return new Viewbox { Child=pad, Stretch=Stretch.Uniform, StretchDirection=StretchDirection.Both, MaxWidth=680 };

        void Add(FrameworkElement element, double x, double y, double width, double height)
        {
            element.Width = width;
            element.Height = height;
            Canvas.SetLeft(element, x);
            Canvas.SetTop(element, y);
            pad.Children.Add(element);
        }

    }

    UIElement BuildEncoders()
    {
        var panel=new StackPanel();
        panel.Children.Add(Label("Encodeurs",22,Text,true));
        var table=new Grid { Margin=new Thickness(0,12,0,0) };
        table.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(35) });
        foreach (var _ in EncoderGestures)
            table.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
        table.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        var headings=new TextBlock[EncoderGestures.Length];
        for(int i=0;i<EncoderGestures.Length;i++)
        {
            var label=Mono(EncoderGestures[i].Caption.Replace("Rotation ","").ToUpperInvariant(),10,Pale);
            label.Margin=new Thickness(7,0,0,7);
            headings[i]=label;
            Grid.SetColumn(label,i+1);
            table.Children.Add(label);
        }
        for(int i=1;i<=3;i++)
        {
            table.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
            var number=Mono($"E{i}",14,Blue);
            number.VerticalAlignment=VerticalAlignment.Center;
            Grid.SetRow(number,i);
            table.Children.Add(number);
            for(int j=0;j<EncoderGestures.Length;j++)
            {
                var label=AssignmentSummary($"E{i}{EncoderGestures[j].Suffix}");
                AutomationProperties.SetLabeledBy(label,headings[j]);
                var tile=SummaryTile(label);
                tile.Margin=new Thickness(4,0,0,6);
                Grid.SetRow(tile,i);
                Grid.SetColumn(tile,j+1);
                table.Children.Add(tile);
            }
        }
        panel.Children.Add(table);
        return Panel(panel,18);
    }

    static Border SummaryTile(UIElement content) => new()
    {
        Child=content, Background=Raised, BorderBrush=Edge, BorderThickness=new Thickness(1),
        CornerRadius=new CornerRadius(9), Padding=new Thickness(8,6,8,6), MinHeight=48
    };

    TextBlock AssignmentSummary(string key)
    {
        var label=Label("",12,Text,true);
        label.VerticalAlignment=VerticalAlignment.Center;
        label.TextWrapping=TextWrapping.Wrap;
        label.TextTrimming=TextTrimming.CharacterEllipsis;
        label.MaxHeight=36;
        summaries[key]=label;
        UpdateSummary(key);
        return label;
    }

    void UpdateSummary(string key)
    {
        string value=AssignmentEditor.LabelFor(scripts[key]);
        var label=summaries[key];
        label.Text=value;
        label.ToolTip=value;
    }

    void EditEncoder(int encoder)
    {
        var dialog=new Window
        {
            Owner=this, Title=$"Encodeur E{encoder}", Width=460,
            SizeToContent=SizeToContent.Height, WindowStartupLocation=WindowStartupLocation.CenterOwner
        };
        var panel=new StackPanel { Margin=new Thickness(22) };
        panel.Children.Add(Label("Choisir le geste à modifier",22,Text,true));
        string? selected=null;
        foreach(var (suffix,caption) in EncoderGestures)
        {
            string key=$"E{encoder}{suffix}";
            var button=Button("",()=>{selected=key;dialog.DialogResult=true;});
            var label=Label($"{caption}  ·  {AssignmentEditor.LabelFor(scripts[key])}",14,Text,true);
            label.TextWrapping=TextWrapping.Wrap;
            button.Content=label;
            button.HorizontalContentAlignment=HorizontalAlignment.Left;
            button.Margin=new Thickness(0,8,0,0);
            panel.Children.Add(button);
        }
        Frame(dialog,panel);
        editing=true;
        try { dialog.ShowDialog(); }
        finally { editing=false; }
        if(selected!=null) Edit(selected);
    }

    void Edit(string key)
    {
        FlashControl(key);
        ShowAction(key,scripts[key],false);
        var editor=new AssignmentEditor(key,scripts[key]) { Owner=this };
        editing=true;
        try
        {
            if(editor.ShowDialog()!=true||editor.Result==null) return;
            var updated=new Dictionary<string,string>(scripts) { [key]=editor.Result };
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path+".tmp",JsonSerializer.Serialize(updated,new JsonSerializerOptions { WriteIndented=true }));
            File.Move(path+".tmp",path,true);
            scripts[key]=editor.Result;
            UpdateSummary(key);
            if(key[0]=='B') UpdateKeycap(key);
            ShowAction(key,editor.Result,false);
        }
        catch(Exception ex) { ShowPadMessage("ENREGISTREMENT",ex.Message); }
        finally { editing=false; }
    }

    void Load()
    {
        try
        {
            if(!File.Exists(path))return;
            var saved=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(path));
            if(saved!=null)
                foreach(var (key,script) in saved)
                    if(scripts.ContainsKey(key)&&script!=null)
                        scripts[key]=key=="B3" && script=="open:spotify:" ? "open:deezer:" : script;
        }
        catch(Exception) { ShowPadMessage("CONFIGURATION","Impossible de charger les réglages"); }
    }

    void UpdateConnection(string message)
    {
        bool connected=message=="Connecté";
        touchPanel.Connection(connected);
        status.Text=message;
        indicator.Foreground=connected?Green:Blue;
        tray.Text=connected?"M’PAD — Connecté":"M’PAD — Déconnecté";
    }

    void Packet(byte type,byte index,sbyte value)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if(!enabled||editing) return;
            string? control=type switch
            {
                1 when value==1&&index is >=1 and <=6 => "B"+index,
                1 when value==1&&index is >=7 and <=9 => $"E{index-6}P",
                2 when index is >=1 and <=3&&value is 1 or -1 => $"E{index}"+(value>0?"+":"-"),
                _=>null
            };
            if(control!=null&&scripts.TryGetValue(control,out var script))
            {
                FlashControl(control);
                ShowAction(control,script);
                queue.Writer.TryWrite((control,script));
            }
        });
    }

    async Task RunMacros()
    {
        await foreach(var (control,script) in queue.Reader.ReadAllAsync())
        {
            if(editing||!enabled) continue;
            try
            {
                var feedback=await Actions.Execute(script);
                if(feedback!=null)
                    ShowPadMessage("SORTIE AUDIO",feedback.Replace("Sortie audio  ·  ",""));
            }
            catch(Exception ex) { ShowPadMessage("ACTION IMPOSSIBLE",ex.Message); }
        }
    }

    void UpdateKeycap(string key)
    {
        var button=controls[key];
        string value=AssignmentEditor.LabelFor(scripts[key]);
        var lines=new StackPanel { Width=82 };
        var id=Mono(key,14,BlueLight);
        id.TextAlignment=TextAlignment.Center;
        lines.Children.Add(id);
        var legend=Label(value,11.5,Text,true);
        legend.Margin=new Thickness(0,5,0,0);
        legend.TextWrapping=TextWrapping.Wrap;
        legend.MaxHeight=36;
        legend.TextAlignment=TextAlignment.Center;
        legend.TextTrimming=TextTrimming.CharacterEllipsis;
        lines.Children.Add(legend);
        button.Content=lines;
        button.ToolTip=value;
        AutomationProperties.SetName(button,$"{key} : {value}");
    }

    void ShowAction(string control,string script,bool executed=true)
    {
        var label=AssignmentEditor.LabelFor(script);
        string gesture=control[0]=='B'?control:control[..2]+(control[2] switch {'-'=>" ↶",'+' =>" ↷",_=>" ↓"});
        padGesture.Text=gesture;
        ShowPadMessage(executed?"DERNIÈRE ACTION":"ACTION CONFIGURÉE",label);
    }

    void ShowPadMessage(string title,string message)
    {
        padActionTitle.Text=title;
        padAction.Text=message;
        padAction.ToolTip=message;
    }

    void FlashControl(string key)
    {
        string physical=key[0]=='E'?key[..2]:key;
        if(controls.TryGetValue(physical,out var padButton)) _=Pulse(padButton);
    }

    async Task Pulse(Button button)
    {
        var previous=pulses.TryGetValue(button,out var pulse)?pulse:(button.Background,button.BorderBrush,0);
        int version=previous.Item3+1;
        pulses[button]=(previous.Item1,previous.Item2,version);
        button.Background=Signal;
        button.BorderBrush=Blue;
        if (SystemParameters.ClientAreaAnimation)
        {
            button.Effect = new DropShadowEffect
            {
                Color=Color.FromRgb(57,193,255), ShadowDepth=0, BlurRadius=18, Opacity=.65
            };
            var travel = new TranslateTransform();
            button.RenderTransform = travel;
            travel.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(3,0,TimeSpan.FromMilliseconds(310)) { EasingFunction=new QuadraticEase { EasingMode=EasingMode.EaseOut } });
        }
        await Task.Delay(460);
        if(pulses.TryGetValue(button,out var current)&&current.Version==version)
        {
            button.Background=current.Fill;
            button.BorderBrush=current.Edge;
            button.Effect=null;
            pulses.Remove(button);
        }
    }

    void Open() { Show(); if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal; Activate(); }
    void Exit()
    {
        exiting=true;
        touchPanel.Dispose();
        ble.Dispose();
        tray.Visible=false;
        tray.Dispose();
        trayIcon.Dispose();
        queue.Writer.TryComplete();
        Application.Current.Shutdown();
    }

    const string StartupKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static bool IsStartup() { using var key=Registry.CurrentUser.OpenSubKey(StartupKey); return key?.GetValue("MPAD")!=null; }
    void SetStartupSafely(bool on)
    {
        try
        {
            using var key=Registry.CurrentUser.CreateSubKey(StartupKey);
            if(on)key.SetValue("MPAD",$"\"{Environment.ProcessPath}\" --tray");
            else key.DeleteValue("MPAD",false);
        }
        catch(Exception ex) { ShowPadMessage("PARAMÈTRES",ex.Message); }
    }

    void ShowSettings(string section)
    {
        if(!IsVisible) Open();
        settingsView ??= BuildSettings();
        mainView.Content=settingsView;
        selectSettingsSection?.Invoke(section);
    }

    UIElement BuildSettings()
    {
        var general=new StackPanel();
        var startup=new CheckBox { Content="Démarrer avec Windows", Foreground=Text, Margin=new Thickness(0,5,0,14) };
        startup.Click+=(_,_)=>SetStartupSafely(startup.IsChecked==true);
        general.Children.Add(startup);
        var description=Label("Fermer la fenêtre laisse M’PAD actif dans la zone de notification.",13,Pale);
        description.TextWrapping=TextWrapping.Wrap;
        general.Children.Add(description);

        var sections=new List<(string Title,UIElement View)> { ("Général",general) };
        sections.AddRange(touchPanel.BuildSettings());
        var root=new DockPanel();
        var menu=new StackPanel();
        var menuHeading=Label("Paramètres",19,Text,true);
        menuHeading.Margin=new Thickness(2,0,0,15);
        menu.Children.Add(menuHeading);
        var navigation=Panel(menu,16);
        navigation.Width=188;
        navigation.Margin=new Thickness(0,0,16,0);
        DockPanel.SetDock(navigation,Dock.Left);
        root.Children.Add(navigation);
        var heading=Label("",26,Text,true);
        heading.Margin=new Thickness(0,0,0,16);
        var details=new DockPanel();
        DockPanel.SetDock(heading,Dock.Top);
        details.Children.Add(heading);
        var content=new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        details.Children.Add(content);
        root.Children.Add(Panel(details,22));

        var buttons=new Dictionary<string,Button>();
        void Select(string title)
        {
            if (settingsSection=="Écran tactile" && title!=settingsSection) touchPanel.LeaveSettings();
            settingsSection=title;
            heading.Text=title;
            startup.IsChecked=IsStartup();
            content.Content=sections.First(section=>section.Title==title).View;
            content.ScrollToTop();
            foreach(var (name,button) in buttons) {
                button.Background=name==title?Signal:Surface;
                button.BorderBrush=name==title?Blue:Edge;
            }
        }
        foreach(var (title,_) in sections) {
            var button=Button(title,()=>Select(title),Surface);
            button.HorizontalContentAlignment=HorizontalAlignment.Left;
            button.Margin=new Thickness(0,0,0,6);
            buttons.Add(title,button);
            menu.Children.Add(button);
        }
        selectSettingsSection=Select;
        return root;
    }
}
