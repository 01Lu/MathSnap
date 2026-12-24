using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MathSnap {
 internal sealed partial class Desktop {
    void InstallSupport(){
        var host=Find<Grid>("SupportHost");
        var original=Program.Picture("support");
        var qr=new CroppedBitmap(original,new Int32Rect(191,659,898,898));
        qr.Freeze();
        var img=new Image{Source=qr,Width=144,Height=144};
        RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);
        var heart=Text("♥",17,"#FF708B");
        var title=Text("支持作者",14,"#203E78",true);
        var head=Row(heart,Space(6),title);
        var paper=new Border{Child=img,Background=Brushes.White,CornerRadius=new CornerRadius(10),
            Margin=new Thickness(0,8,0,8),ClipToBounds=true,BorderBrush=Paint("#E2EBFF"),BorderThickness=new Thickness(1)};
        var hint=Row(Text("支付宝扫码",12,"#587199"),Space(8),Text("放大 ↗",12,"#285DEA",true));
        var stack=Group(head,paper,hint);
        foreach(FrameworkElement el in stack.Children)el.HorizontalAlignment=HorizontalAlignment.Center;
        var bg=new LinearGradientBrush(Color.FromRgb(231,240,255),Color.FromRgb(250,252,255),75);
        var card=new Border{Child=stack,Width=160,CornerRadius=new CornerRadius(16),Background=bg,
            BorderBrush=Paint("#D5E4FF"),BorderThickness=new Thickness(1),Padding=new Thickness(0,10,0,11)};
        var shadow=new Border{CornerRadius=new CornerRadius(16),Background=Brushes.White};var layer=new Grid{UseLayoutRounding=true};layer.Children.Add(shadow);layer.Children.Add(card);shadow.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(55,98,185),BlurRadius=10,ShadowDepth=3,Direction=270,Opacity=.10};
        card.MouseEnter+=delegate{card.BorderBrush=Paint("#85AEFF");};
        card.MouseLeave+=delegate{card.BorderBrush=Paint("#D5E4FF");};
        var button=Btn("",delegate{
            var large=new Image{Source=original,Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(large,BitmapScalingMode.HighQuality);
            var dialog=new Window{Owner=Window,Title="支持作者 · 支付宝扫码",WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Width=420,Height=Math.Min(650,SystemParameters.WorkArea.Height-20),Content=large,Background=Brushes.White,ShowInTaskbar=false};
            dialog.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)dialog.Close();};
            dialog.ShowDialog();
        },null,"flat","支持作者 · 点击查看支付宝收款码");
        button.Content=layer;button.Padding=new Thickness(0);button.Background=Brushes.Transparent;button.BorderThickness=new Thickness(0);button.HorizontalAlignment=HorizontalAlignment.Center;button.Template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))};
        button.Cursor=Cursors.Hand;
        host.Children.Add(button);
        host.SizeChanged+=delegate{
            double h=host.ActualHeight;
            img.Height=img.Width=Math.Min(132,Math.Max(0,h-93));
            paper.Visibility=hint.Visibility=h<175?Visibility.Collapsed:Visibility.Visible;
            title.Text=h<175?"支持作者  ↗":"支持作者";
            button.Visibility=h<49?Visibility.Collapsed:Visibility.Visible;
        };
    }
 }
}


