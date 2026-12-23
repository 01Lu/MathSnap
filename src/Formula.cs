using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MathSnap
{
    // Conservative preflight for automatic paste. Never run TeX or expand user macros.
    internal static class Formula
    {
        static HashSet<string> Words(string text)
        {
            return new HashSet<string>(Regex.Split(text.Trim(), @"\s+"),StringComparer.Ordinal);
        }

        static readonly HashSet<string> Environments = Words(
            "matrix pmatrix bmatrix Bmatrix vmatrix Vmatrix smallmatrix array cases aligned split gathered");
        static readonly HashSet<string> TextCommands = Words(
            "text textrm textbf textit operatorname mbox mathrm mathsf mathit mathtt mathbf mathcal mathbb mathfrak mathscr");
        static readonly HashSet<string> OneArg = Words(
            "sqrt bar hat widehat tilde widetilde dot ddot dddot vec acute grave check breve mathring underline overline overbrace underbrace overrightarrow overleftarrow overleftrightarrow boldsymbol bm pmb boxed phantom cancel");
        static readonly HashSet<string> TwoArgs = Words("frac binom overset underset stackrel");
        static readonly HashSet<string> Controls = Words(@"
            alpha beta gamma delta epsilon varepsilon zeta eta theta vartheta iota kappa varkappa lambda mu nu xi omicron pi varpi rho varrho sigma varsigma tau upsilon phi varphi chi psi omega
            Alpha Beta Gamma Delta Epsilon Zeta Eta Theta Iota Kappa Lambda Mu Nu Xi Omicron Pi Rho Sigma Tau Upsilon Phi Chi Psi Omega
            sum prod coprod int iint iiint iiiint oint oiint oiiint bigcap bigcup bigvee bigwedge bigoplus bigotimes bigodot biguplus bigsqcup
            lim limsup liminf sup inf min max arg det gcd Pr sin cos tan cot sec csc arcsin arccos arctan arccot sinh cosh tanh coth exp log ln lg mod bmod pmod dim ker hom deg
            pm mp times div cdot cdotp ldotp ast star circ bullet diamond wr amalg setminus smallsetminus uplus oplus ominus otimes oslash odot bigcirc sim simeq approx asymp cong equiv doteq dots ldots cdots vdots ddots
            eq ne neq ge le geq leq geqslant leqslant gg ll gtrsim lesssim propto prec succ preceq succeq in notin ni subset supset subseteq supseteq subsetneq supsetneq nsubseteq nsupseteq sqsubset sqsupset sqsubseteq sqsupseteq
            div mid nmid parallel nparallel perp bot top models vdash dashv bowtie cap cup sqcap sqcup wedge vee land lor neg lnot not forall exists nexists emptyset varnothing
            infty partial nabla ell hbar imath jmath Re Im wp aleph beth angle measuredangle triangle triangleleft triangleright bigtriangleup bigtriangledown square Box Delta prime dagger ddagger degree flat natural sharp clubsuit heartsuit spadesuit diamondsuit
            to gets mapsto longmapsto leftarrow rightarrow leftrightarrow Leftarrow Rightarrow Leftrightarrow longleftarrow longrightarrow longleftrightarrow Longleftarrow Longrightarrow Longleftrightarrow
            uparrow downarrow updownarrow Uparrow Downarrow Updownarrow nearrow searrow swarrow nwarrow implies iff implies hookrightarrow hookleftarrow rightleftharpoons
            langle rangle lbrace rbrace lfloor rfloor lceil rceil lvert rvert lVert rVert vert Vert backslash
            big Big bigg Bigg bigl bigr Bigl Bigr biggl biggr Biggl Biggr limits nolimits displaystyle textstyle scriptstyle scriptscriptstyle quad qquad enspace thinspace medspace thickspace
            rm bf it cal sf tt therefore because colon dotsb dotsc dotsm dotso hline");
        static readonly HashSet<string> NeutralFences = Words(@". | / \| \vert \Vert");
        static readonly Regex Token = new Regex(
            @"\\(?<env>begin|end)\s*\{(?<name>[a-zA-Z]+)\}|\\(?<size>left|right)\s*(?<fence>\\(?:[a-zA-Z]+|[{}|])|[()[\].|/])|\\(?:[a-zA-Z]+|.)|[a-zA-Z]+|\s+|.",
            RegexOptions.CultureInvariant);
        static readonly Regex Prose = new Regex(
            @"\b(?:here|this|that|is|the|and|or|no|answer|latex|formula|result|sorry|unknown|unclear|invalid|error|uncertain|null|undefined|none|nan|ocr|cannot|not|image|math|output|sure|text)\b",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly HashSet<string> PlainFunctions = Words(
            "sin cos tan cot sec csc arcsin arccos arctan sinh cosh tanh coth sqrt exp log ln lim limsup liminf min max sum int det arg inf sup mod gcd rank diag");
        static readonly Dictionary<string,string> Closing = new Dictionary<string,string> {
            {"(",")"},{"[","]"},{@"\{",@"\}"},{@"\lbrace",@"\rbrace"},{@"\langle",@"\rangle"},
            {@"\lfloor",@"\rfloor"},{@"\lceil",@"\rceil"},{@"\lvert",@"\rvert"},{@"\lVert",@"\rVert"}
        };

        // Some models use Unicode mathematical alphabets instead of TeX commands.
        // Change only the mathematical bold alphabets, never infer weight from case.
        static string DecodeWeight(Match m)
        {
            int cp=char.ConvertToUtf32(m.Value,0);
            bool upright=(cp>=0x1D400&&cp<=0x1D433)||(cp>=0x1D6A8&&cp<=0x1D6E1)||(cp>=0x1D7CE&&cp<=0x1D7D7);
            bool italic=(cp>=0x1D468&&cp<=0x1D49B)||(cp>=0x1D71C&&cp<=0x1D755);
            if(!upright&&!italic)return m.Value;
            var plain=m.Value.Normalize(System.Text.NormalizationForm.FormKC);
            return (upright?@"\mathbf{":@"\boldsymbol{")+plain+"}";
        }

        // Remove only presentation wrappers, leaving the source available for correction.
        internal static string Clean(string raw)
        {
            string s=(raw??"").Trim().Trim('\uFEFF').Trim();
            var block=Regex.Match(s,@"\A\x60{3}(?:latex|tex|math)?[ \t]*\r?\n([\s\S]*?)\r?\n?\x60{3}\z",
                RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            if(block.Success)s=block.Groups[1].Value.Trim();
            for(int pass=0;pass<5 && s.Length>1;pass++)
            {
                int n=0;
                if(s.StartsWith("$$",StringComparison.Ordinal)&&s.EndsWith("$$",StringComparison.Ordinal)&&s.Length>=4)n=2;
                else if((s[0]=='$'&&s[s.Length-1]=='$')||(s[0]==96&&s[s.Length-1]==96&&s.IndexOf((char)96,1)==s.Length-1))n=1;
                else if((s.StartsWith(@"\[",StringComparison.Ordinal)&&s.EndsWith(@"\]",StringComparison.Ordinal))||
                        (s.StartsWith(@"\(",StringComparison.Ordinal)&&s.EndsWith(@"\)",StringComparison.Ordinal)))n=2;
                if(n>0){s=s.Substring(n,s.Length-2*n).Trim();continue;}
                var outer=Regex.Match(s,@"\A\\begin\s*\{(equation\*?|displaymath|math)\}([\s\S]*)\\end\s*\{\1\}\z");
                if(!outer.Success)break;
                s=outer.Groups[2].Value.Trim();
            }
            return s;
        }

        static FormatException Problem(string reason)
        {
            return new FormatException(reason+"，请校对公式后再复制。");
        }

        static void CheckFence(string expected, string actual, bool hasComma)
        {
            if(expected==actual||expected=="."||actual==".")return;
            // [a,b) and (a,b] are valid half-open intervals.
            if(hasComma&&((expected==")"&&actual=="]")||(expected=="]"&&actual==")")))return;
            throw Problem("括号不匹配");
        }

        // Non-expanding lookahead for missing operands (including unbraced \frac12).
        static int Operand(string s,int index)
        {
            while(index<s.Length && char.IsWhiteSpace(s[index]))index++;
            if(index==s.Length||"}]_^&".IndexOf(s[index])>=0)throw Problem("缺少公式参数");
            if(s[index]=='{')
            {
                int depth=1,start=++index;
                for(;index<s.Length;index++)
                {
                    if(s[index]=='\\'){index++;continue;}
                    if(s[index]=='{')depth++;
                    if(s[index]=='}'&&--depth==0)
                    {
                        if(s.Substring(start,index-start).Trim().Length==0)throw Problem("存在空白公式参数");
                        return index+1;
                    }
                }
                throw Problem("花括号未闭合");
            }
            if(s[index]!='\\')return index+1;
            if(++index==s.Length||s[index]=='\\')throw Problem("公式参数不完整");
            if(!char.IsLetter(s[index]))return index+1;
            while(index<s.Length && char.IsLetter(s[index]))index++;
            return index;
        }

        internal static string ForMathType(string raw)
        {
            if(raw!=null && raw.Length>16000)throw Problem("识别结果过长");
            string s=Clean(raw);
            if(s.Length==0)throw Problem("未识别到公式");
            if(Regex.IsMatch(s,@"(?i)\[?\bUNCERTAIN\b\]?|[\p{Cf}\uFFFD]|[^\S \t\r\n]")||
               Regex.IsMatch(s,@"[\x00-\x08\x0B\x0C\x0E-\x1F\x7F]"))throw Problem("存在无法辨认的符号");
            s=Regex.Replace(s,@"^\\(?:displaystyle|textstyle)(?![a-zA-Z])\s*","");
            s=Regex.Replace(s,@"\\[dt](frac|binom)(?![a-zA-Z])",@"\$1");
            s=Regex.Replace(s,@"(?:\\(?:label|tag\*?)\s*\{[^{}\\\r\n]{1,64}\}\s*)+$","");
            if(s.IndexOf('\uD835')>=0)s=Regex.Replace(s,@"\uD835[\uDC00-\uDFFF]",DecodeWeight);
            // Accept bare labels only in a separate, otherwise plain Chinese table cell.
            if(Regex.IsMatch(s,@"\\begin\s*\{(?:cases|array)\}")){
                // Drop only typed row-spacing directives, never a mathematical interval.
                s=Regex.Replace(s,@"(\\\\)\s*\[\s*[+-]?(?:\d{1,3}(?:\.\d{1,3})?|\.\d{1,3})(?:pt|em|ex|mm|cm)\s*\]","$1");
                s=Regex.Replace(s,@"(&\s*)([\u3400-\u9fff][\u3400-\u9fff，。；、：,.; ]{0,119})(?=\s*(?:\\\\|\\end\s*\{(?:cases|array)\}))",
                    m=>m.Groups[1].Value+@"\text{"+m.Groups[2].Value.Trim()+"}");
            }
            s=s.Trim().Replace('−','-');
            if(s.Length==0)throw Problem("未识别到公式");
            var stack=new Stack<string>();
            int environments=0, textDepth=-1;
            bool content=false, nextText=false, separate=false, hasComma=s.Contains(",");
            foreach(Match item in Token.Matches(s))
            {
                string t=item.Value;
                int pos=item.Index, end=pos+t.Length;
                if(stack.Count>128)throw Problem("嵌套层级过深");
                if(char.IsWhiteSpace(t[0]))
                {
                    if(stack.Count==0 && (t.Contains("\n")||t.Contains("\r")) && pos>0 && end<s.Length
                       && "=+*/-,<>".IndexOf(s[pos-1])<0 && "=+*/-,<>".IndexOf(s[end])<0 && s[end]!='{' && s[end]!='\\')
                        separate=true;
                    continue;
                }
                if(item.Groups["env"].Success)
                {
                    string name=item.Groups["name"].Value;
                    if(!Environments.Contains(name))throw Problem("暂不支持此公式环境");
                    if(item.Groups["env"].Value=="begin"){stack.Push("env:"+name);environments++;}
                    else {
                        if(stack.Count==0||stack.Pop()!="env:"+name)throw Problem("矩阵或分段环境不匹配");
                        environments--;
                    }
                    continue;
                }
                if(item.Groups["size"].Success)
                {
                    string fence=item.Groups["fence"].Value;
                    if(item.Groups["size"].Value=="left")
                    {
                        string closing;
                        if(!Closing.TryGetValue(fence,out closing))
                        {
                            if(!NeutralFences.Contains(fence))throw Problem("定界符不受支持");
                            closing=fence;
                        }
                        stack.Push("left:"+closing);
                    }
                    else
                    {
                        if(stack.Count==0||!stack.Peek().StartsWith("left:",StringComparison.Ordinal))throw Problem("左右定界符不匹配");
                        if(!Closing.ContainsValue(fence)&&!NeutralFences.Contains(fence))throw Problem("定界符不受支持");
                        CheckFence(stack.Pop().Substring(5),fence,hasComma);
                    }
                    continue;
                }
                if(t=="{")
                {
                    stack.Push("}");
                    if(nextText&&textDepth<0)textDepth=stack.Count;
                    nextText=false;
                    continue;
                }
                nextText=false;
                if(t=="}")
                {
                    if(textDepth==stack.Count)textDepth=-1;
                    if(stack.Count==0||stack.Pop()!="}")throw Problem("花括号不匹配");
                    continue;
                }
                if(textDepth<0 && Closing.ContainsKey(t)){stack.Push(Closing[t]);continue;}
                if(textDepth<0 && Closing.ContainsValue(t))
                {
                    if(stack.Count==0)throw Problem("括号不匹配");
                    CheckFence(stack.Pop(),t,hasComma);
                    continue;
                }
                if(t=="&"||t==@"\\")
                {
                    if(environments==0)throw Problem("发现多个公式或未包裹的换行");
                    continue;
                }
                if(t[0]=='\\')
                {
                    string name=t.Substring(1);
                    if(name.Length==1&&@",;:! %$#&_/>|".IndexOf(name[0])>=0)continue;
                    if(TwoArgs.Contains(name))Operand(s,Operand(s,end));
                    else if(OneArg.Contains(name)||TextCommands.Contains(name))
                    {
                        nextText=TextCommands.Contains(name);
                        if(name=="sqrt")
                        {
                            int i=end;while(i<s.Length&&char.IsWhiteSpace(s[i]))i++;
                            if(i<s.Length&&s[i]=='[')
                            {
                                end=s.IndexOf(']',i)+1;
                                if(end<=i+2)throw Problem("根指数不完整");
                            }
                        }
                        Operand(s,end);
                        if(name!="text"&&name!="mbox"&&name!="textrm"&&name!="textit"&&name!="textbf")content=true;
                    }
                    else if(!Controls.Contains(name))throw Problem("存在不支持的 TeX 命令");
                    else if(name!="quad"&&name!="qquad"&&name!="displaystyle"&&name!="textstyle")content=true;
                    continue;
                }
                if(t=="_"||t=="^"){Operand(s,end);continue;}
                if(t[0]==96||"$%#".Contains(t))throw Problem("存在多余的标记或注释");
                if(textDepth>=0)continue;
                if(Regex.IsMatch(t,@"[\u3040-\u30ff\u3400-\u9fff]")||Prose.IsMatch(t)||
                   (t.Length>=4 && t!=t.ToUpperInvariant() && !PlainFunctions.Contains(t)))
                    throw Problem("识别结果可能包含说明文字");
                if(char.IsLetterOrDigit(t[0])||char.IsSymbol(t[0]))content=true;
            }
            if(stack.Count>0)throw Problem("公式的括号或环境未闭合");
            if(separate||Regex.IsMatch(s,@"=[^=&;\\\r\n]*(?:\r?\n|;|\\qquad\b)[^&\r\n]*="))throw Problem("识别结果可能包含多个公式");
            if(!content || (s.Length>1 && "=+-*/".IndexOf(s[s.Length-1])>=0))throw Problem("公式不完整");
            return Regex.Replace(s,@"[ \t]*[\r\n]+[ \t]*"," ");
        }
    }
}
