using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace UmiLink;

// A real, non-activating Windows window remains available when the main
// application lives in the tray. Closing the indicator ends its own lease.
internal sealed class ScreenIndicator : Window,IDisposable
{
    internal ScreenIndicator(LinkServer.ScreenNotice notice)
    {
        Title="Umi Link · Chia sẻ màn hình";
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowActivated=false;
        ShowInTaskbar=false;Topmost=true;AllowsTransparency=true;Background=Brushes.Transparent;
        SizeToContent=SizeToContent.WidthAndHeight;
        var panel=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        panel.Children.Add(new System.Windows.Shapes.Ellipse{Height=9,Width=9,
            Fill=new SolidColorBrush(notice.Control?Color.FromRgb(255,158,119):Color.FromRgb(83,216,176)),Margin=new Thickness(3,0,9,0)});
        var label=new TextBlock{Text=Json.Limit(notice.Name,22)+(notice.Control?" · Đang điều khiển":" · Đang xem")+" · "+(notice.Index+1),
            VerticalAlignment=VerticalAlignment.Center,Foreground=Brushes.White,FontSize=13,FontWeight=FontWeights.Medium};
        label.MouseLeftButtonDown+=(_,e)=>{if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)DragMove();};
        panel.Children.Add(label);
        var stop=new Button{Content="Dừng",Padding=new Thickness(12,4,12,4),Background=new SolidColorBrush(Color.FromRgb(176,43,67)),
            BorderThickness=new Thickness(0),Foreground=Brushes.White,Margin=new Thickness(14,0,0,0),FontWeight=FontWeights.SemiBold};
        stop.Click+=(_,_)=>notice.Stop();
        panel.Children.Add(stop);
        Content=new Border{Background=new SolidColorBrush(Color.FromRgb(29,31,44)),CornerRadius=new CornerRadius(11),
            BorderThickness=new Thickness(1),BorderBrush=new SolidColorBrush(Color.FromRgb(109,114,143)),Padding=new Thickness(10,6,6,6),Child=panel};
        WindowStartupLocation=WindowStartupLocation.Manual;
        Loaded+=(_,_)=>{
            var work=SystemParameters.WorkArea;
            Left=work.Left+(work.Width-ActualWidth)/2;Top=work.Bottom-ActualHeight-12;
        };
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)notice.Stop();};
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)notice.Stop();};
        Closed+=(_,_)=>notice.Stop();
    }
    public void Dispose()=>Dispatcher.BeginInvoke(()=>{if(IsVisible)Close();});
}
