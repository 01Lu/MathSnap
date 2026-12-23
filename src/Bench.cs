using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MathSnap
{
    internal sealed class Bench
    {
        internal readonly string Name,Tex;
        Bench(string name,string tex){Name=name;Tex=tex;}
        internal static readonly Bench[] All={
            new Bench("01  求根公式",@"x=\frac{-b\pm\sqrt{b^2-4ac}}{2a}"),
            new Bench("02  圆的方程",@"x^2+y^2=25"),
            new Bench("03  勾股定理",@"a^2+b^2=c^2"),
            new Bench("04  平方差",@"a^2-b^2=(a+b)(a-b)"),
            new Bench("05  完全平方",@"(a+b)^2=a^2+2ab+b^2"),
            new Bench("06  分数加法",@"\frac{1}{a}+\frac{1}{b}=\frac{a+b}{ab}"),
            new Bench("07  嵌套分式",@"y=\frac{1}{1+\frac{1}{x}}"),
            new Bench("08  立方根",@"x_{i+1}=\sqrt[3]{x_i}"),
            new Bench("09  复合根式",@"y=\sqrt{1+\sqrt{x}}"),
            new Bench("10  负幂与小数",@"v=0.05\times10^{-3}"),
            new Bench("11  三角恒等式",@"\sin^2 x+\cos^2 x=1"),
            new Bench("12  欧拉公式",@"e^{i\theta}=\cos\theta+i\sin\theta"),
            new Bench("13  自然对数",@"\ln(ab)=\ln a+\ln b"),
            new Bench("14  极限",@"\lim_{x\to0}\frac{\sin x}{x}=1"),
            new Bench("15  一阶导数",@"\frac{\mathrm{d}y}{\mathrm{d}x}=2x"),
            new Bench("16  偏导数",@"\frac{\partial^2 u}{\partial x^2}"),
            new Bench("17  混合偏导",@"\frac{\partial^2 f}{\partial x\partial y}"),
            new Bench("18  高斯积分",@"\int_{-\infty}^{+\infty}e^{-x^2}\,\mathrm{d}x=\sqrt{\pi}"),
            new Bench("19  定积分",@"\int_0^1 x^2\,\mathrm{d}x=\frac{1}{3}"),
            new Bench("20  二重积分",@"\iint_D f(x,y)\,\mathrm{d}x\,\mathrm{d}y"),
            new Bench("21  求和",@"\sum_{k=1}^n k=\frac{n(n+1)}{2}"),
            new Bench("22  平方和",@"\sum_{k=1}^n k^2=\frac{n(n+1)(2n+1)}{6}"),
            new Bench("23  连乘",@"\prod_{k=1}^n k=n!"),
            new Bench("24  等比级数",@"\sum_{k=0}^{\infty}\frac{1}{2^k}=2"),
            new Bench("25  均值",@"\bar{x}=\frac{1}{n}\sum_{i=1}^n x_i"),
            new Bench("26  样本方差",@"s^2=\frac{\sum_{i=1}^n(x_i-\bar{x})^2}{n-1}"),
            new Bench("27  希腊字母",@"\alpha+\beta+\gamma=\pi"),
            new Bench("28  大小写",@"\Delta T=T_2-T_1"),
            new Bench("29  正负号",@"x=1.25\pm0.01"),
            new Bench("30  不等式",@"0\leq x<1"),
            new Bench("31  矩阵",@"\mathbf{A}=\begin{bmatrix}a&b\\c&d\end{bmatrix}"),
            new Bench("32  列向量",@"\begin{pmatrix}x\\y\\z\end{pmatrix}"),
            new Bench("33  行列式",@"\begin{vmatrix}a&b\\c&d\end{vmatrix}=ad-bc"),
            new Bench("34  单位阵",@"I_3=\begin{bmatrix}1&0&0\\0&1&0\\0&0&1\end{bmatrix}"),
            new Bench("35  分段函数",@"f(x)=\begin{cases}x^2&x\geq0\\-x&x<0\end{cases}"),
            new Bench("36  方程组",@"\begin{cases}x+y=3\\x-y=1\end{cases}"),
            new Bench("37  多行推导",@"\begin{aligned}y&=(x+1)^2\\&=x^2+2x+1\end{aligned}"),
            new Bench("38  向量",@"\vec{F}=m\vec{a}"),
            new Bench("39  点积",@"\vec{a}\cdot\vec{b}=ab\cos\theta"),
            new Bench("40  叉积",@"\vec{c}=\vec{a}\times\vec{b}"),
            new Bench("41  动力学",@"\mathbf{M}\ddot{\mathbf{x}}+\mathbf{C}\dot{\mathbf{x}}+\mathbf{K}\mathbf{x}=\mathbf{F}(t)"),
            new Bench("42  简谐运动",@"\ddot{x}+\omega^2x=0"),
            new Bench("43  阻尼比",@"\zeta=\frac{c}{2\sqrt{mk}}"),
            new Bench("44  固有频率",@"\omega_n=\sqrt{\frac{k}{m}}"),
            new Bench("45  胡克定律",@"\sigma=E\varepsilon"),
            new Bench("46  弯曲应力",@"\sigma=\frac{My}{I}"),
            new Bench("47  波动方程",@"\frac{\partial^2 u}{\partial t^2}=c^2\left(\frac{\partial^2 u}{\partial x^2}+\frac{\partial^2 u}{\partial y^2}\right)"),
            new Bench("48  热传导",@"\frac{\partial T}{\partial t}=\alpha\nabla^2T"),
            new Bench("49  动能",@"E_k=\frac{1}{2}mv^2"),
            new Bench("50  质能关系",@"E=mc^2"),
            new Bench("51  中文分段与粗体",@"\boldsymbol{F}^{d}(k)=\begin{cases}\boldsymbol{F}_{0}^{d},&\text{设备启动准备阶段，}\\\boldsymbol{F}_{q}^{d},&\text{数据采集阶段，}\\\boldsymbol{F}_{q}^{d},&\text{实时数据处理阶段，}\\\boldsymbol{F}_{0}^{d},&\text{设备停机检查阶段。}\end{cases}"),
            new Bench("52  短公式下标",@"E_{p}(k)"),
            new Bench("53  粗细对比",@"F_{q}+\mathbf{F}_{q}+\boldsymbol{F}_{q}+\boldsymbol{\alpha}+\alpha"),
        };
        internal BitmapSource Picture()
        {
            var paper=new Border{Padding=new Thickness(32,24,32,24),Child=MathPreview.Render(Tex,32),Background=Brushes.White};
            paper.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            paper.Arrange(new Rect(paper.DesiredSize));paper.UpdateLayout();
            var image=new RenderTargetBitmap((int)Math.Ceiling(paper.ActualWidth),(int)Math.Ceiling(paper.ActualHeight),96,96,PixelFormats.Pbgra32);
            image.Render(paper);image.Freeze();
            return image;
        }
    }
}
