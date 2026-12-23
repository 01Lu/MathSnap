using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Windows;
using System.IO;

namespace MathSnap
{
    // Generated only from validated TeX. Never import model-provided XML or external entities.
    internal static partial class MathPreview
    {
        internal static string MathML(string tex,bool paired=false)
        {
            if(tex.Length>3000)throw new FormatException("公式过长，请分段或切换 TeX 模式。");
            try {
                var box=new Reader(Formula.ForMathType(tex),true,paired).ReadAll(20);
                return "<math xmlns=\"http://www.w3.org/1998/Math/MathML\">"+box.Markup+"</math>";
            }
            catch(FormatException){throw new FormatException("当前结构无法转换为 MathML，请核对源码或使用「其他格式」复制带 $ 的 TeX。");}
        }
        // ASCII references survive a receiver which decodes plain text with a legacy code page.
        static string Escape(string value)
        {
            var b=new StringBuilder();
            for(int i=0;i<value.Length;i++){
                int c=char.ConvertToUtf32(value,i);
                if(c>65535)i++;
                if(c>126 || c=='&'||c=='<'||c=='>')b.Append("&#x").Append(c.ToString("X",CultureInfo.InvariantCulture)).Append(';');
                else b.Append((char)c);
            }
            return b.ToString();
        }
        static string TokenXml(string tag,string value,string variant="")
        {
            string attr=variant==""?"":" mathvariant=\""+variant+"\"";
            return "<"+tag+attr+">"+Escape(value)+"</"+tag+">";
        }
        static string Variant(string style)
        {
            switch(style){
                case "mathbf":return "bold";
                case "boldsymbol":case "bm":return "bold-italic";
                case "mathrm":return "normal";
                case "mathit":return "italic";
                case "mathsf":return "sans-serif";
                case "mathtt":return "monospace";
                case "mathscr":case "mathcal":return "script";
                case "mathbb":return "double-struck";
                case "mathfrak":return "fraktur";
                default:return "";
            }
        }
        static string FenceXml(string s)
        {
            return s=="."||s==""?"":"<mo fence=\"true\" stretchy=\"true\">"+Escape(s)+"</mo>";
        }
        static string ScriptXml(Box core,Box sup,Box sub,bool limits)
        {
            string tag=limits?(sup==null?"munder":sub==null?"mover":"munderover"):
                (sup==null?"msub":sub==null?"msup":"msubsup");
            return "<"+tag+">"+core.Markup+(sub==null?"":sub.Markup)+(sup==null?"":sup.Markup)+"</"+tag+">";
        }
        static string AccentXml(string name,string content)
        {
            string sign;
            switch(name){
                case "overrightarrow":case "vec":sign="→";break;
                case "overleftarrow":sign="←";break;
                case "overleftrightarrow":sign="↔";break;
                case "hat":case "widehat":sign="^";break;
                case "dot":sign="˙";break;
                case "ddot":sign="¨";break;
                case "dddot":sign="⃛";break;
                case "underline":return "<munder accentunder=\"true\">"+content+"<mo>_</mo></munder>";
                case "tilde":case "widetilde":sign="~";break;
                default:sign="¯";break;
            }
            return "<mover accent=\"true\">"+content+TokenXml("mo",sign)+"</mover>";
        }
    }

    internal static class MathTransfer
    {
        static readonly Regex Chinese=new Regex(@"[\u3000-\u303f\u3400-\u9fff\uf900-\ufaff\uff01-\uff60]");
        static readonly Regex Bold=new Regex(@"\\(?:mathbf|boldsymbol|bm|bf|textbf)(?![a-zA-Z])");
        internal static string Smart(string tex,bool paired=false)
        {
            if(Chinese.IsMatch(tex))return MathPreview.MathML(tex,paired);
            if(Bold.IsMatch(tex)){
                try{return MathPreview.MathML(tex,paired);}
                catch(FormatException){return "$"+tex+"$";}
            }
            if((tex.Contains("_")||tex.Contains("^"))&&!tex.Contains(@"\"))return "$"+tex+"$";
            return tex;
        }
        internal static bool IsMathML(string payload)
        {
            return payload.StartsWith("<math xmlns=\"http://www.w3.org/1998/Math/MathML\">",StringComparison.Ordinal);
        }
        internal static DataObject ClipboardData(string payload,bool mathType)
        {
            var data=new DataObject(DataFormats.UnicodeText,payload);
            if(mathType && IsMathML(payload)){
                var bytes=Encoding.UTF8.GetBytes(payload+"\0");
                foreach(string name in new[]{"MathML","MathML Presentation"})
                    data.SetData(name,new MemoryStream(bytes,false),false);
            }
            return data;
        }
    }
}
