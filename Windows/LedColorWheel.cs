using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MPAD;

sealed class LedColorWheel : FrameworkElement
{
    const int Diameter=176;
    const double Radius=Diameter/2.0;
    static readonly BitmapSource Wheel=CreateWheel();
    static readonly Pen Outline=MakePen(Brushes.Black,3);
    static readonly Pen Marker=MakePen(Brushes.White,1.5);
    double hue,saturation;
    Point Center=>new(ActualWidth/2,ActualHeight/2);
    public event Action? SelectionChanged;

    public LedColorWheel()
    {
        Width=Height=Diameter+20;
        Focusable=true;
        Cursor=Cursors.Cross;
        AutomationProperties.SetName(this,"Roue de teinte et de saturation");
    }

    public Color ColorAt(double value)=>FromHsv(hue,saturation,value);

    public void SetColor(Color color)
    {
        double max=Math.Max(color.R,Math.Max(color.G,color.B));
        double min=Math.Min(color.R,Math.Min(color.G,color.B));
        double delta=max-min;
        if(max==0) return;
        saturation=delta/max;
        if(delta>0) {
            double sector=max==color.R?(color.G-color.B)/delta:
                max==color.G?2+(color.B-color.R)/delta:4+(color.R-color.G)/delta;
            hue=(sector/6+1)%1;
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var center=Center;
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        dc.DrawImage(Wheel,new Rect(center.X-Radius,center.Y-Radius,Diameter,Diameter));
        if(IsKeyboardFocused) dc.DrawEllipse(null,Marker,center,Radius+4,Radius+4);
        double angle=hue*Math.Tau;
        var selected=center+new Vector(Math.Cos(angle),Math.Sin(angle))*(Radius*saturation);
        dc.DrawEllipse(null,Outline,selected,6,6);
        dc.DrawEllipse(null,Marker,selected,6,6);
    }

    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsKeyboardFocusedChanged(e);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var point=e.GetPosition(this);
        if((point-Center).Length>Radius+4) return;
        Focus();
        CaptureMouse();
        Select(point);
        e.Handled=true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if(IsMouseCaptured && e.LeftButton==MouseButtonState.Pressed) Select(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if(IsMouseCaptured) ReleaseMouseCapture();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch(e.Key) {
            case Key.Left: hue=(hue+1-1.0/72)%1; break;
            case Key.Right: hue=(hue+1.0/72)%1; break;
            case Key.Up: saturation=Math.Min(1,saturation+0.05); break;
            case Key.Down: saturation=Math.Max(0,saturation-0.05); break;
            default: base.OnKeyDown(e); return;
        }
        e.Handled=true;
        SelectionChanged?.Invoke();
        InvalidateVisual();
    }

    void Select(Point point)
    {
        var offset=point-Center;
        if(offset.Length>0) hue=(Math.Atan2(offset.Y,offset.X)/Math.Tau+1)%1;
        saturation=Math.Min(1,offset.Length/Radius);
        SelectionChanged?.Invoke();
        InvalidateVisual();
    }

    static Pen MakePen(Brush brush,double thickness)
    {
        var pen=new Pen(brush,thickness);
        pen.Freeze();
        return pen;
    }

    static BitmapSource CreateWheel()
    {
        var pixels=new byte[Diameter*Diameter*4];
        for(int y=0;y<Diameter;++y) {
            for(int x=0;x<Diameter;++x) {
                double dx=x+0.5-Radius,dy=y+0.5-Radius;
                double distance=Math.Sqrt(dx*dx+dy*dy);
                var color=FromHsv((Math.Atan2(dy,dx)/Math.Tau+1)%1,Math.Min(1,distance/Radius),1);
                int offset=(y*Diameter+x)*4;
                pixels[offset]=color.B;
                pixels[offset+1]=color.G;
                pixels[offset+2]=color.R;
                pixels[offset+3]=(byte)(255*Math.Clamp(Radius+0.5-distance,0,1));
            }
        }
        var bitmap=BitmapSource.Create(Diameter,Diameter,96,96,PixelFormats.Bgra32,null,pixels,Diameter*4);
        bitmap.Freeze();
        return bitmap;
    }

    static Color FromHsv(double hue,double saturation,double value)
    {
        double sector=hue*6;
        double chroma=value*saturation;
        double mid=chroma*(1-Math.Abs(sector%2-1));
        double low=value-chroma;
        (double r,double g,double b)=(int)sector switch {
            0=>(chroma,mid,0d),1=>(mid,chroma,0d),2=>(0d,chroma,mid),
            3=>(0d,mid,chroma),4=>(mid,0d,chroma),_=>(chroma,0d,mid)
        };
        return Color.FromRgb((byte)Math.Round((r+low)*255),
            (byte)Math.Round((g+low)*255),(byte)Math.Round((b+low)*255));
    }
}
