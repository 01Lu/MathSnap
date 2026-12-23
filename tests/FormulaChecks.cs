using System;
using System.Collections.Generic;

namespace MathSnap
{
    internal static class FormulaChecks
    {
        internal static void Run(Action<bool,string> assert)
        {
            var fence=new string((char)96,3);
            string quadratic=@"x=\frac{-b\pm\sqrt{b^2-4ac}}{2a}";
            string matrix=@"\mathbf{A}=\begin{bmatrix}a&b\\c&d\end{bmatrix}";
            string cases=@"f(x)=\begin{cases}x^2&x\geq0\\-x&x<0\end{cases}";
            string integral=@"\int_{-\infty}^{+\infty}e^{-x^2}\,\mathrm{d}x=\sqrt{\pi}";
            string motion=@"\mathbf{M}\ddot{\mathbf{x}}+\mathbf{C}\dot{\mathbf{x}}+\mathbf{K}\mathbf{x}=\mathbf{F}(t)";
            string partial=@"\left.\frac{\partial f}{\partial x}\right|_{x=0}";
            var accepted=new Dictionary<string,string>{
                {fence+"latex\r\n$$"+quadratic+"$$\r\n"+fence,quadratic},
                {@"\[\displaystyle \dfrac{1}{2}+\tfrac23\]",@"\frac{1}{2}+\frac23"},
                {@"\begin{equation*} x^2+y^2=1 \tag{1}\end{equation*}","x^2+y^2=1"},
                {@"\(x_{i+1}=\sqrt[3]{x_i}\)",@"x_{i+1}=\sqrt[3]{x_i}"},
                {@"\sum_{k=1}^n k=\frac{n(n+1)}{2}",@"\sum_{k=1}^n k=\frac{n(n+1)}{2}"},
                {"𝐅+𝑭+F",@"\mathbf{F}+\boldsymbol{F}+F"},
                {@"f=\begin{cases}x&中文\\[3pt]0&\text{其他}\end{cases}",@"f=\begin{cases}x&\text{中文}\\0&\text{其他}\end{cases}"},
                {matrix,matrix},{cases,cases},{integral,integral},{motion,motion},{partial,partial},
                {"x","x"},{"x^2","x^2"},{@"\alpha",@"\alpha"},{"λ","λ"},
                {@"x\in[0,1)",@"x\in[0,1)"},{@"a+\text{常数}",@"a+\text{常数}"},
                {"x =\n  1","x = 1"}
            };
            foreach(var pair in accepted)
                assert(Formula.ForMathType(pair.Key)==pair.Value,"MathType conversion "+pair.Value);
            string repeated=new string('=',1000)+new string(';',1000)+"x";
            assert(Formula.ForMathType(repeated)==repeated,"bounded scanning of repeated separators");
            int failureCount=0;
            foreach(string invalid in new[]{
                "",null,"[UNCERTAIN]","x+[uncertain]","抱歉，没有找到公式。","Here is the formula: x=1",
                "The answer is 3","$x$ and $y$", "x=1\ny=2","x=1; y=2",@"x=1\\y=2",
                @"\frac{1}{2",@"\frac{1}",@"\sqrt{}",@"\sqrt[3]",@"\frac{}{x}","x^","x_{}","a+(b]",
                @"\begin{matrix}a&b\end{cases}",@"\left(x",@"\left(x\right]",@"\right)",@"\input{abc}",
                @"\write18{abc}",@"\text{\def\x{y}}",@"\href{url}{x}",@"x%note", "x\u202E=1" })
            {
                bool caught=false;
                try { Formula.ForMathType(invalid); }
                catch(FormatException) { caught=true; }
                assert(caught,"reject unreliable formula #"+(++failureCount));
            }
        }
    }
}
