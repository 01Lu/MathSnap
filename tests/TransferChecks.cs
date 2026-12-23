using System;
using System.Xml;
using System.Linq;
using System.Windows;
using System.IO;
using System.Text;
using System.Runtime.InteropServices.ComTypes;

namespace MathSnap
{
    static class TransferChecks
    {
        internal static void Run(Action<bool,string> check)
        {
            var p=new Preferences();
            var sample=Bench.All[50].Tex;
            string xml=p.Wrap(Formula.ForMathType(sample));
            var doc=new XmlDocument{XmlResolver=null};
            doc.LoadXml(xml);
            check(xml.All(c=>c<128) && doc.DocumentElement.NamespaceURI=="http://www.w3.org/1998/Math/MathML","ASCII only MathML envelope");
            check(doc.GetElementsByTagName("mtr").Count==4 && doc.GetElementsByTagName("mtd").Count==8 &&
                doc.GetElementsByTagName("mtext").Cast<XmlNode>().Select(t=>t.InnerText).SequenceEqual(new[]{"设备启动准备阶段，","数据采集阶段，","实时数据处理阶段，","设备停机检查阶段。"}),"Chinese 4-row cases and punctuation survive XML roundtrip");
            check(doc.GetElementsByTagName("msubsup").Count==4 && doc.GetElementsByTagName("msubsup")[1].InnerText=="Fqd","lower then upper script order");
            check(doc.SelectNodes("//*[@mathvariant='bold-italic']").Count==5,"only five F are bold italic");
            check(doc.SelectNodes("//*[local-name()='mfenced' and @open='{' and @close='']/*[local-name()='mtable' and @columnalign='left']").Count==1 &&
                doc.SelectNodes("//*[local-name()='mo' and text()='{']").Count==0,"single editable fence owns the whole table");
            check(doc.SelectNodes("//*[local-name()='mtd' and @columnalign='left']").Count==8 &&
                doc.SelectNodes("//*[local-name()='mtr'][2]/*[local-name()='mtd'][2]/*[local-name()='mspace' and @width='2em']").Count==1,
                "all cells left aligned and short Chinese row balanced without padding the text");
            var oldText=doc.DocumentElement.InnerText;
            p.PairedCases=true;
            doc.LoadXml(p.Wrap(Formula.ForMathType(sample)));
            check(doc.SelectNodes("//*[local-name()='mo' and @form='prefix' and @stretchy='true' and @minsize='4em' and text()='{']").Count==1 &&
                doc.SelectNodes("//*[local-name()='mo' and @form='postfix' and not(text())]").Count==1 &&
                doc.DocumentElement.InnerText==oldText.Replace("=","={"),"alternate fence, invisible right delimiter, unchanged content");
            check(p.Wrap("E_{p}(k)")=="$E_{p}(k)$" && MathPreview.MathML("E_{p}(k)",true)==MathPreview.MathML("E_{p}(k)"),
                "no changes to verified subscript path");
            p.PairedCases=false;
            doc.LoadXml(MathPreview.MathML(@"\left\{\begin{array}{ll}a&\text{甲乙}\\b&\text{乙}\end{array}\right."));
            check(doc.GetElementsByTagName("mfenced").Count==1 && doc.GetElementsByTagName("mtr").Count==2,"explicit left array uses same fence");
            doc.LoadXml(MathPreview.MathML(@"\left\{\begin{array}{rc}x&1\\y&2\end{array}\right."));
            check(doc.GetElementsByTagName("mtable")[0].Attributes["columnalign"].Value=="right center","keep mathematical array alignment");
            doc.LoadXml(MathPreview.MathML(@"\begin{cases}x&\text{甲\&<x>}\\0&\text{其他}\end{cases}"));
            check(doc.GetElementsByTagName("x").Count==0 && doc.GetElementsByTagName("mtext")[0].InnerText=="甲&<x>" &&
                doc.GetElementsByTagName("mspace").Count==0,"mixed labels remain escaped and unpadded");
            doc.LoadXml(MathPreview.MathML(@"\begin{bmatrix}1&2\\3&4\end{bmatrix}"));
            check(doc.GetElementsByTagName("mfenced").Count==0 && doc.GetElementsByTagName("mtable")[0].Attributes["columnalign"].Value=="center center","other matrix fences unchanged");
            var clip=MathTransfer.ClipboardData(xml,true);
            check(clip.GetText()==xml,"Unicode text fallback");
            foreach(string fmt in new[]{"MathML","MathML Presentation"}){
                var bytes=((MemoryStream)clip.GetData(fmt,false)).ToArray();
                check(Encoding.UTF8.GetString(bytes)==xml+"\0","null terminated "+fmt);
                Tests.VerifyNative(clip,DataFormats.GetDataFormat(fmt).Id,TYMED.TYMED_HGLOBAL);
            }
            check(p.Wrap("E_{p}(k)")=="$E_{p}(k)$" && p.Wrap("E_p(k)")=="$E_p(k)$","short TeX always delimited");
            doc.LoadXml(MathPreview.MathML("E_{p}(k)"));
            check(doc.GetElementsByTagName("msub")[0].InnerText=="Ep" && doc.DocumentElement.InnerText=="Ep(k)","structured subscript without literal braces");
            doc.LoadXml(p.Wrap(Formula.ForMathType(@"F+\mathbf{F}+\bm{F}_{p}+\boldsymbol{\alpha}+\alpha")));
            check(doc.SelectNodes("//*[@mathvariant='bold']").Count==1 && doc.SelectNodes("//*[@mathvariant='bold-italic']").Count==2,"mixed regular bold Greek and aliases");
            doc.LoadXml(p.Wrap(Formula.ForMathType(@"y=\begin{cases}x&保持阶段\\0&恢复阶段\end{cases}")));
            check(doc.GetElementsByTagName("mtext").Count==2,"bare Chinese condition cells");
            doc.LoadXml(MathPreview.MathML(@"x+\text{中文\&<test>}"));
            check(doc.GetElementsByTagName("test").Count==0 && doc.DocumentElement.InnerText=="x+中文&<test>","literal cannot introduce XML markup");
            p.ActivePasteMode=4;check(p.Wrap(sample)==sample,"legacy plain TeX");
            p.ActivePasteMode=5;
            foreach(var item in Bench.All)doc.LoadXml(p.Wrap(Formula.ForMathType(item.Tex)));
            check(true,"all samples parse as MathML");
        }
    }
}
