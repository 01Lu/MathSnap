using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MathSnap
{
    internal static class PreviewChecks
    {
        static FrameworkElement Layout(string s,double size)
        {
            FrameworkElement visual=MathPreview.Render(s,size);
            visual.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            visual.Arrange(new Rect(visual.DesiredSize));visual.UpdateLayout();
            return visual;
        }

        internal static void Run(Action<bool,string> assert)
        {
            var examples=new []{
                @"x=\frac{-b\pm\sqrt{b^2-4ac}}{2a}",
                @"\int_{-\infty}^{+\infty}e^{-x^2}\,\mathrm{d}x=\sqrt{\pi}",
                @"\sum_{k=1}^n k=\frac{n(n+1)}{2}",
                @"\frac{\partial^2 u}{\partial t^2}=c^2\left(\frac{\partial^2 u}{\partial x^2}+\frac{\partial^2 u}{\partial y^2}\right)",
                @"f(x)=\begin{cases}x^2&x\geq0\\-x&x<0\end{cases}",
                @"\mathbf{A}=\begin{bmatrix}a&b\\c&d\end{bmatrix}",
                @"\vec{F}=m\vec{a}",
                @"\mathbf{M}\ddot{\mathbf{x}}+\mathbf{C}\dot{\mathbf{x}}+\mathbf{K}\mathbf{x}=\mathbf{F}(t)",
                @"\alpha+\beta+\gamma=\pi",
                @"x_{i+1}=\sqrt[3]{x_i}"
            };
            foreach(string s in examples)
            {
                var element=Layout(s,25);
                int width=(int)element.ActualWidth,height=(int)element.ActualHeight;
                var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                bitmap.Render(element);
                byte[] bytes=new byte[width*height*4];
                bitmap.CopyPixels(bytes,width*4,0);
                int ink=0;bool edge=false;
                for(int i=0;i<width*height;i++)
                    if(bytes[4*i+3]>40)
                    {
                        ink++;
                        if(i%width==0||i%width==width-1||i<width||i>=width*(height-1))edge=true;
                    }
                assert(width>30&&height>14&&ink>50&&!edge,"offline preview "+s);
            }
            assert(Layout("x",30).ActualWidth>Layout("x",15).ActualWidth,"scalable preview");
            assert(Layout(@"\frac{1}{2}",22).ActualHeight>Layout("1/2",22).ActualHeight,"stacked fraction");
            foreach(string invalid in new[]{null,"", @"\unsupported{x}",@"\begin{bmatrix}a&b\\[3pt]c&d\end{bmatrix}",@"\sqrt{", @"\input{test}",new string('x',3100),new string('{',100)+"x"+new string('}',100)})
            {
                bool rejected=false;
                try{MathPreview.Render(invalid,23);}catch(FormatException){rejected=true;}
                assert(rejected,"unsupported or invalid preview");
            }
        }
    }
}