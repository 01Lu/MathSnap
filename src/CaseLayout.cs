using System;
using System.Globalization;
using System.Text;
using System.Xml;

namespace MathSnap
{
    internal static partial class MathPreview
    {
        // Only inspect the bounded XML built by Reader, never user/model XML.
        // \begin{cases} and \left\{ \begin{array} ... \right. share this path.
        static string LeftBraceGroup(string body,bool paired)
        {
            if(body.IndexOf("<mtable ",StringComparison.Ordinal)<0)return null;
            var doc=new XmlDocument{XmlResolver=null};
            doc.LoadXml(body);
            XmlElement table=doc.DocumentElement;
            while(table!=null && table.Name=="mrow" && table.ChildNodes.Count==1)
                table=table.FirstChild as XmlElement;
            if(table==null || table.Name!="mtable" || table.ChildNodes.Count<2)return null;
            string[] align=table.GetAttribute("columnalign").Split(' ');
            bool labels=align.Length==2;
            int longest=0;
            foreach(XmlElement row in table.ChildNodes){
                if(!labels)break;
                var label=row.LastChild;
                var texts=label.SelectNodes(".//mtext");
                if(texts.Count!=1 || texts[0].InnerText!=label.InnerText || !FullWidthLabel(label.InnerText))
                    labels=false;
                else longest=Math.Max(longest,label.InnerText.Length);
            }
            if(labels)align[0]=align[1]="left";
            // MathType can center a cell when only a multi-value table alignment is present.
            bool same=true;
            foreach(string a in align)if(a!=align[0])same=false;
            table.SetAttribute("columnalign",same?align[0]:String.Join(" ",align));
            foreach(XmlElement row in table.ChildNodes){
                for(int j=0;j<align.Length;j++){
                    var cell=(XmlElement)row.ChildNodes[j];
                    cell.SetAttribute("columnalign",align[j]);
                    // Keep the content editable. Balance full-width labels in importers
                    // which center the column despite explicit left alignment.
                    if(labels && j==1 && longest>cell.InnerText.Length){
                        var space=doc.CreateElement("mspace");
                        space.SetAttribute("width",(longest-cell.InnerText.Length).ToString(CultureInfo.InvariantCulture)+"em");
                        cell.AppendChild(space);
                    }
                }
            }
            string content=AsciiMarkup(table.OuterXml);
            if(!paired)return "<mfenced open=\"{\" close=\"\">"+content+"</mfenced>";
            // Alternate for importers which require both fence operators. The right
            // delimiter is invisible, not a literal dot or closing curly bracket.
            string height=table.ChildNodes.Count.ToString(CultureInfo.InvariantCulture);
            return "<mrow><mo form=\"prefix\" fence=\"true\" stretchy=\"true\" symmetric=\"true\" minsize=\""+
                height+"em\">{</mo>"+content+"<mo form=\"postfix\" fence=\"true\" stretchy=\"true\"></mo></mrow>";
        }

        static bool FullWidthLabel(string label)
        {
            bool han=false;
            foreach(char c in label){
                if(c>=0x3400 && c<=0x9fff)han=true;
                else if(!(c>=0x3000 && c<=0x303f || c>=0xff01 && c<=0xff60))return false;
            }
            return han;
        }

        static string AsciiMarkup(string xml)
        {
            var result=new StringBuilder();
            for(int i=0;i<xml.Length;i++){
                int c=char.ConvertToUtf32(xml,i);
                if(c>65535)i++;
                if(c>126)result.Append("&#x").Append(c.ToString("X",CultureInfo.InvariantCulture)).Append(';');
                else result.Append((char)c);
            }
            return result.ToString();
        }
    }
}
