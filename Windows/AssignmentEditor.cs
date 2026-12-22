using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Forms = System.Windows.Forms;
using static MPAD.Studio;

namespace MPAD;

sealed class AssignmentEditor : Window
{
    static readonly (string Script, string Caption)[] Presets =
    {
        ("audio-", "Sortie audio précédente"), ("audio+", "Sortie audio suivante"),
        ("volume-", "Baisser le volume"), ("volume+", "Monter le volume"), ("mute", "Couper / rétablir le son"),
        ("previous", "Piste précédente"), ("next", "Piste suivante"), ("play", "Lecture / pause"),
        ("open:discord://-/channels/@me", "Ouvrir Discord"), ("open:https://www.youtube.com/", "Ouvrir YouTube"),
        ("open:spotify:", "Ouvrir Spotify"), ("open:chrome.exe", "Ouvrir Chrome"),
        ("open:explorer.exe", "Ouvrir l’Explorateur"), ("", "Aucune action")
    };

    readonly Button capture;
    readonly Button save;
    readonly WrapPanel preview;
    readonly TextBlock previewHeading;
    readonly Border previewFrame;
    readonly string original;
    string pending;
    bool listening, sequence;
    readonly List<string> recorded=new();
    public string? Result { get; private set; }

    public AssignmentEditor(string control, string current)
    {
        original=pending=current;
        Title="Affectation";
        Width=520;
        SizeToContent=SizeToContent.Height;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new StackPanel { Margin=new Thickness(22,20,22,22) };
        root.Children.Add(Label(NameFor(control),28,Text,true));
        previewHeading=Mono("ACTION ACTUELLE",11,Blue);
        preview=new WrapPanel { Margin=new Thickness(0,10,0,0) };
        var readout=new StackPanel();
        readout.Children.Add(previewHeading);
        readout.Children.Add(preview);
        previewFrame=Panel(readout,14);
        previewFrame.Background=Gradient("#112C44","#0B1526",60);
        previewFrame.Margin=new Thickness(0,14,0,12);
        root.Children.Add(previewFrame);
        capture=Button("Enregistrer un raccourci clavier",()=>StartCapture(false),Signal,BlueLight,10);
        capture.Padding=new Thickness(12,10,12,10);
        capture.HorizontalAlignment=HorizontalAlignment.Stretch;
        capture.Margin=new Thickness(0,0,0,12);
        root.Children.Add(capture);
        var recordSequence=Button("Enregistrer une séquence de touches",()=>StartCapture(true));
        recordSequence.Margin=new Thickness(0,0,0,10);
        root.Children.Add(recordSequence);

        var instruction=Label("Pour une séquence, joue les touches dans l’ordre puis clique sur Terminer.",12,Pale);
        instruction.TextWrapping=TextWrapping.Wrap;
        instruction.Margin=new Thickness(0,0,0,15);
        root.Children.Add(instruction);
        var choices=new StackPanel();
        var list=new ScrollViewer
        {
            Content=choices, MaxHeight=166, Visibility=Visibility.Collapsed,
            Margin=new Thickness(0,6,0,0), VerticalScrollBarVisibility=ScrollBarVisibility.Auto
        };
        var toggle=Button("Actions intégrées  ⌄",() =>
        {
            StopCapture();
            list.Visibility=list.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        });
        AutomationProperties.SetName(toggle,"Actions intégrées");
        root.Children.Add(toggle);
        root.Children.Add(list);
        foreach(var preset in Presets)
        {
            var item=Button(preset.Caption,() =>
            {
                StopCapture();
                SetPending(preset.Script);
                list.Visibility=Visibility.Collapsed;
            },Surface);
            item.HorizontalContentAlignment=HorizontalAlignment.Left;
            item.Margin=new Thickness(0,0,8,4);
            choices.Children.Add(item);
        }

        var buttons=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(0,21,0,0) };
        var cancel=Button("Annuler",()=>Close(),Surface);
        cancel.Margin=new Thickness(0,0,8,0);
        buttons.Children.Add(cancel);
        save=Button("Appliquer",()=>{Result=pending;DialogResult=true;},BlueLight,Background);
        save.FontWeight=FontWeights.SemiBold;
        save.IsEnabled=false;
        buttons.Children.Add(save);
        root.Children.Add(buttons);
        SetPending(current);

        PreviewKeyDown+=(_,e) =>
        {
            if(!listening) return;
            e.Handled=true;
            if(CapturedShortcut(e) is not { } shortcut) return;
            if(sequence) {
                if(recorded.Count>=24) return;
                recorded.Add(shortcut);
                ShowSequence();
            } else {
                StopCapture();
                SetPending(shortcut);
            }
        };
        Deactivated+=(_,_)=>StopCapture();
        Frame(this,root);
    }

    void StartCapture(bool multiple)
    {
        if(listening) {
            if(sequence && recorded.Count>0) SetPending(string.Join("\nwait:80\n",recorded));
            StopCapture();
            return;
        }
        recorded.Clear();
        sequence=multiple;
        listening=true;
        capture.Content=sequence?"Terminer la séquence":"En écoute… · Cliquer pour arrêter";
        previewHeading.Text="CAPTURE CLAVIER";
        previewFrame.BorderBrush=Blue;
        preview.Children.Clear();
        preview.Children.Add(Label(sequence?"Joue les touches dans l’ordre.":"Appuie sur la combinaison voulue.",16,BlueLight,true));
        save.IsEnabled=false;
        Keyboard.Focus(capture);
    }

    void ShowSequence()
    {
        preview.Children.Clear();
        var text=Label(string.Join("  →  ",recorded.Select(LabelFor)),14,BlueLight,true);
        text.TextWrapping=TextWrapping.Wrap;
        text.MaxWidth=424;
        preview.Children.Add(text);
    }

    void StopCapture()
    {
        if(!listening)return;
        listening=false;
        capture.Content="Enregistrer un raccourci clavier";
        SetPending(pending);
    }

    internal static string? CapturedShortcut(KeyEventArgs e)
    {
        Key key=e.Key==Key.System?e.SystemKey:e.Key;
        if(IsModifier(key)||e.IsRepeat) return null;
        int vk=KeyInterop.VirtualKeyFromKey(key);
        return vk is >0 and <=255 ? ShortcutFor(vk,Keyboard.Modifiers) : null;
    }

    void SetPending(string script)
    {
        pending=script;
        previewHeading.Text=script==original?"ACTION ACTUELLE":"NOUVELLE ACTION";
        previewFrame.BorderBrush=script==original?Edge:Blue;
        preview.Children.Clear();
        if (script.StartsWith("key:",StringComparison.OrdinalIgnoreCase) && !script.Contains('\n'))
        {
            foreach (var key in script[4..].Split('+',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
            {
                var cap=new Border
                {
                    Child=Mono(KeyCaption(key),15,BlueLight),
                    Padding=new Thickness(10,6,10,6), CornerRadius=new CornerRadius(8),
                    Background=Raised, BorderBrush=Ink("#477191"), BorderThickness=new Thickness(1),
                    Margin=new Thickness(0,0,6,4)
                };
                preview.Children.Add(cap);
            }
        }
        if (preview.Children.Count==0)
        {
            var label=Label(LabelFor(script),16,BlueLight,true);
            label.TextWrapping=TextWrapping.Wrap;
            label.MaxWidth=424;
            preview.Children.Add(label);
        }
        save.IsEnabled=script!=original&&!listening;
    }

    static bool IsModifier(Key key) => key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
        or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;

    internal static string ShortcutFor(int vk,ModifierKeys modifiers)
    {
        var keys=new List<string>();
        if(modifiers.HasFlag(ModifierKeys.Control))keys.Add("Ctrl");
        if(modifiers.HasFlag(ModifierKeys.Shift))keys.Add("Shift");
        if(modifiers.HasFlag(ModifierKeys.Alt))keys.Add("Alt");
        if(modifiers.HasFlag(ModifierKeys.Windows))keys.Add("Win");
        keys.Add(vk is >=48 and <=57?((char)vk).ToString():((Forms.Keys)vk).ToString());
        return "key:"+string.Join("+",keys);
    }

    static string NameFor(string control) => control[0]=='B' ? $"Touche {control[1]}"
        : $"E{control[1]} · "+(control[2] switch { '-' => "Gauche", '+' => "Droite", _ => "Appui" });

    public static string LabelFor(string script)
    {
        var lines=script.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        if(lines.Length>1) {
            var actions=lines.Where(line=>!line.StartsWith("wait:",StringComparison.OrdinalIgnoreCase)).ToArray();
            if(actions.Length>1 && actions.All(line=>line.StartsWith("key:",StringComparison.OrdinalIgnoreCase)))
                return string.Join(" → ",actions.Select(LabelFor));
            return $"Macro · {lines.Length} actions";
        }
        if(lines.Length==0)return "Aucune action";
        string line=lines[0];
        foreach(var preset in Presets)
            if(string.Equals(preset.Script,line,StringComparison.OrdinalIgnoreCase))return preset.Caption;
        if(line.StartsWith("key:",StringComparison.OrdinalIgnoreCase))
            return string.Join(" + ", line[4..].Split('+',StringSplitOptions.TrimEntries).Select(KeyCaption));
        return line.StartsWith("open:",StringComparison.OrdinalIgnoreCase)?"Ouvrir "+line[5..]
            : line.StartsWith("text:",StringComparison.OrdinalIgnoreCase)?"Insérer du texte":"Macro personnalisée";
    }

    static string KeyCaption(string key) => key switch
    {
        "Return"=>"Entrée", "Escape"=>"Échap", "Back"=>"Retour arrière", "Space"=>"Espace",
        "Left"=>"←", "Right"=>"→", "Up"=>"↑", "Down"=>"↓", "Oemplus"=>"+",
        "OemMinus"=>"−", "Oemcomma"=>",", "OemPeriod"=>".", _=>key
    };
}
