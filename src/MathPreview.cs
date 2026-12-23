using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace MathSnap
{
    // This preview uses only paths and text glyphs. There is no macro expansion,
    // browser, external resource lookup, or execution of the supplied TeX.
    internal static partial class MathPreview
    {
        static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(22, 39, 71));
        static readonly Typeface Face = new Typeface("Cambria Math, Cambria, Microsoft YaHei UI");
        static readonly Typeface Bold = new Typeface(new FontFamily("Cambria Math, Cambria, Microsoft YaHei UI"),
            FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
        const double Axis = .253;

        internal static FrameworkElement Render(string tex, double fontSize)
        {
            if (tex == null || tex.Trim().Length == 0) throw new FormatException("请输入公式。");
            if (tex.Length > 3000) throw new FormatException("公式过长，请分段预览。");
            if (double.IsNaN(fontSize) || fontSize<6 || fontSize>128) throw new FormatException("字号超出预览范围。");
            var parser = new Reader(Formula.ForMathType(tex));
            var box = parser.ReadAll(fontSize);
            var drawing = new DrawingGroup();
            using (DrawingContext dc = drawing.Open()) box.Draw(dc,3,3+box.Above);
            drawing.Freeze();
            return new Surface(drawing,box.Right+6,box.Above+box.Below+6);
        }

        // Each live history row owns its own frozen drawing. No global formula cache.
        internal static FrameworkElement Thumbnail(Shot row)
        {
            if(row.ThumbTex!=row.Latex || row.Thumb==null)
            {
                var rendered=(Surface)Render(row.Latex,17);
                row.Thumb=rendered.image;
                row.ThumbSize=new Size(rendered.Width,rendered.Height);
                row.ThumbTex=row.Latex;
                return rendered;
            }
            return new Surface(row.Thumb,row.ThumbSize.Width,row.ThumbSize.Height);
        }

        sealed class Surface : FrameworkElement
        {
            internal readonly Drawing image;
            internal Surface(Drawing image, double w, double h)
            {
                this.image=image;
                Width=Math.Ceiling(w); Height=Math.Ceiling(h);
                VerticalAlignment=VerticalAlignment.Center;
                HorizontalAlignment=HorizontalAlignment.Center;
                SnapsToDevicePixels=false;
            }
            protected override void OnRender(DrawingContext dc) { dc.DrawDrawing(image); }
        }

        // Coordinates are relative to the left end of the alphabetic baseline.
        // Child placements preserve the baseline, even for tall nested fractions.
        sealed class Box
        {
            public double Above, Below, Right;
            public string Markup;
            public bool Limits, Large;
            public readonly List<Action<DrawingContext,double,double>> Draws = new List<Action<DrawingContext,double,double>>();
            public void Draw(DrawingContext dc,double x,double y)
            {
                foreach(var d in Draws)d(dc,x,y);
            }
            public void At(Box child,double x,double y)
            {
                if(child==null)return;
                Right=Math.Max(Right,x+child.Right);
                Above=Math.Max(Above,child.Above-y);
                Below=Math.Max(Below,child.Below+y);
                if(Right>32000 || Above+Below>5000)throw new FormatException("公式尺寸超过预览范围。");
                Draws.Add((dc,l,b)=>child.Draw(dc,x+l,y+b));
            }
            public void Center(Box child, double width,double y)
            {
                if(child!=null)At(child,(width-child.Right)/2,y);
            }
            public void Stroke(double x,double y,double u,double v,double thickness)
            {
                var pen = new Pen(Ink,Math.Max(.68,thickness));
                pen.Freeze();
                Draws.Add((dc,l,b)=>dc.DrawLine(pen,new Point(l+x,b+y),new Point(l+u,b+v)));
                Above=Math.Max(Above,-Math.Min(y,v));
                Below=Math.Max(Below,Math.Max(y,v));
                Right=Math.Max(Right,Math.Max(x,u));
            }
        }

        static Box Fraction(Box n,Box d,double em,bool rule)
        {
            double width=Math.Max(n.Right,d.Right)+.24*em, y=-Axis*em;
            var b=new Box{Right=width};
            b.Center(n,width,y-.16*em-n.Below);
            b.Center(d,width,y+.16*em+d.Above);
            if(n.Markup!=null)b.Markup=(rule?"<mfrac>":"<mfrac linethickness=\"0\">")+n.Markup+d.Markup+"</mfrac>";
            if(rule)b.Stroke(0,y,width,y,.046*em);
            return b;
        }

        static Box Scripts(Box core,Box sup,Box sub,double em,bool limits)
        {
            if(sup==null&&sub==null)return core;
            var b=new Box();
            if(core.Markup!=null)b.Markup=ScriptXml(core,sup,sub,limits);
            if(limits)
            {
                var w=Math.Max(core.Right,Math.Max(sub==null?0:sub.Right,sup==null?0:sup.Right));
                b.Center(core,w,0);
                if(sup!=null)b.Center(sup,w,-core.Above-.1*em-sup.Below);
                if(sub!=null)b.Center(sub,w,core.Below+.1*em+sub.Above);
            }
            else
            {
                b.At(core,0,0);
                double top=Math.Max(.43*em,core.Above-.24*em);
                double bottom=Math.Max(.24*em,core.Below+.12*em);
                if(sup!=null)top=Math.Max(top,sup.Below+.29*em);
                if(sub!=null)bottom=Math.Max(bottom,sub.Above-.28*em);
                if(sub!=null&&sup!=null)
                    bottom=Math.Max(bottom,sup.Below+sub.Above+.13*em-top);
                b.At(sup,core.Right+.035*em,-top);
                b.At(sub,Math.Max(core.Right*(core.Large?.76:1),0)+.018*em,bottom);
                b.Right+=.025*em;
            }
            return b;
        }

        static Box Root(Box arg,Box index,double em)
        {
            var b=new Box();
            if(arg.Markup!=null)b.Markup=index==null?"<msqrt>"+arg.Markup+"</msqrt>":"<mroot>"+arg.Markup+index.Markup+"</mroot>";
            double h=Math.Max(arg.Above,.58*em)+.12*em, bottom=arg.Below+.07*em;
            double x=index==null?.03*em:Math.Max(.03*em,index.Right-.13*em);
            double w=x+.72*em;
            if(index!=null)b.At(index,0,bottom-.60*(bottom+h)-index.Below);
            b.At(arg,w,0);
            double a=bottom-.42*(bottom+h);
            b.Stroke(x,a,x+.13*em,a-.05*em,.042*em);
            b.Stroke(x+.12*em,a-.07*em,x+.30*em,bottom,.078*em);
            b.Stroke(x+.30*em,bottom+.015*em,x+.62*em,-h,.044*em);
            b.Stroke(x+.60*em,-h,w+arg.Right+.045*em,-h,.044*em);
            return b;
        }

        static readonly Dictionary<string,string> Names=Symbols();
        static Dictionary<string,string> Symbols()
        {
            var table=new Dictionary<string,string>(StringComparer.Ordinal);
            string pairs=@"alpha α beta β gamma γ delta δ epsilon ϵ varepsilon ε zeta ζ eta η theta θ vartheta ϑ
                iota ι kappa κ varkappa ϰ lambda λ mu μ nu ν xi ξ omicron ο pi π varpi ϖ rho ρ varrho ϱ sigma σ varsigma ς tau τ
                upsilon υ phi ϕ varphi φ chi χ psi ψ omega ω Gamma Γ Delta Δ Theta Θ Lambda Λ Xi Ξ Pi Π Sigma Σ Upsilon Υ Phi Φ Psi Ψ Omega Ω
                int ∫ iint ∬ iiint ∭ iiiint ⨌ oint ∮ oiint ∯ oiiint ∰ sum ∑ prod ∏ coprod ∐ bigcap ⋂ bigcup ⋃ bigvee ⋁ bigwedge ⋀
                partial ∂ nabla ∇ ell ℓ infty ∞ hbar ℏ forall ∀ exists ∃ nexists ∄ emptyset ∅ varnothing ∅ neg ¬ lnot ¬
                to → gets ← mapsto ↦ longmapsto ⟼ leftarrow ← rightarrow → leftrightarrow ↔ Leftarrow ⇐ Rightarrow ⇒ Leftrightarrow ⇔
                longleftarrow ⟵ longrightarrow ⟶ longleftrightarrow ⟷ Longleftarrow ⟸ Longrightarrow ⟹ Longleftrightarrow ⟺
                implies ⇒ iff ⇔ uparrow ↑ downarrow ↓ updownarrow ↕ nearrow ↗ searrow ↘ swarrow ↙ nwarrow ↖
                pm ± mp ∓ times × div ÷ cdot ⋅ cdotp ⋅ circ ∘ star ⋆ ast ∗ oplus ⊕ otimes ⊗ odot ⊙ ominus ⊖ bullet •
                sim ∼ simeq ≃ approx ≈ asymp ≍ cong ≅ equiv ≡ neq ≠ ne ≠ leq ≤ le ≤ geq ≥ ge ≥ geqslant ⩾ leqslant ⩽
                gg ≫ ll ≪ gtrsim ≳ lesssim ≲ propto ∝ prec ≺ succ ≻ in ∈ notin ∉ ni ∋ subset ⊂ superset ⊃ supset ⊃
                subseteq ⊆ supseteq ⊇ subsetneq ⊊ supsetneq ⊋ setminus ∖ cap ∩ cup ∪ wedge ∧ vee ∨ land ∧ lor ∨
                perp ⊥ mid ∣ parallel ∥ top ⊤ bot ⊥ Re ℜ Im ℑ aleph ℵ angle ∠ triangle △ square □ Box □ prime ′ degree °
                dots … ldots … cdots ⋯ vdots ⋮ ddots ⋱ therefore ∴ because ∵ colon : langle ⟨ rangle ⟩
                lbrace { rbrace } lfloor ⌊ rfloor ⌋ lceil ⌈ rceil ⌉ lvert | rvert | lVert ‖ rVert ‖ vert | Vert ‖ | ‖
                { { } } % % $ $ # # _ _ & & backslash ∖";
            var a=pairs.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            for(int i=0;i<a.Length;i+=2)table[a[i]]=a[i+1];
            return table;
        }
        static bool Listed(string s,string words)
        {
            return (" "+words+" ").Contains(" "+s+" ");
        }
        static string Variable(string c,string font)
        {
            if(c.Length!=1)return c;
            int i=c[0];
            bool upper=i>=65&&i<=90, lower=i>=97&&i<=122;
            if(!upper&&!lower)return c;
            int baseCode=0;
            switch(font)
            {
                case "mathbb":baseCode=0x1D538;break;
                case "mathcal":case "mathscr":baseCode=0x1D49C;break;
                case "mathfrak":baseCode=0x1D504;break;
                case "mathbf":baseCode=0x1D400;break;
                case "boldsymbol":case "bm":baseCode=0x1D468;break;
                case "mathsf":baseCode=0x1D5A0;break;
                case "mathtt":baseCode=0x1D670;break;
                case "mathit":case "":baseCode=0x1D434;break;
                default:return c;
            }
            string exceptions=baseCode==0x1D538?"CHNPQRZ":baseCode==0x1D49C?"BEFHILMRego":baseCode==0x1D504?"CHIRZ":baseCode==0x1D434?"h":"";
            int at=exceptions.IndexOf(c,StringComparison.Ordinal);
            if(at>=0)return (baseCode==0x1D538?"ℂℍℕℙℚℝℤ":baseCode==0x1D49C?"ℬℰℱℋℐℒℳℛℯℊℴ":baseCode==0x1D504?"ℭℌℑℜℨ":"ℎ")[at].ToString();
            return char.ConvertFromUtf32(baseCode+i-(upper?65:71));
        }


        // Ink bounds avoid counting the unusually tall empty leading of Cambria Math.
        static Box Letter(string s,double em,bool bold=false,double stretch=0)
        {
            var t=new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                bold?Bold:Face,em,Ink,1.0);
            Geometry outline=t.BuildGeometry(new Point(0,-t.Baseline));
            Rect r=outline.Bounds;
            if(r.IsEmpty||r.Height<.001)return new Box{Right=t.WidthIncludingTrailingWhitespace};
            outline.Freeze();
            double x=Math.Max(0,-r.Left),scale=1,dy=0;
            if(stretch>0)
            {
                scale=stretch/r.Height;dy=-em*Axis-(r.Top+r.Height/2)*scale;
            }
            var trans=new MatrixTransform(1,0,0,scale,x,dy);
            trans.Freeze();
            var b=new Box {Right=x+Math.Max(r.Right,t.WidthIncludingTrailingWhitespace),
                Above=Math.Max(0,-r.Top*scale-dy),Below=Math.Max(0,r.Bottom*scale+dy)};
            b.Draws.Add((dc,l,y)=>{
                dc.PushTransform(new TranslateTransform(l,y));
                dc.PushTransform(trans);
                dc.DrawGeometry(Ink,null,outline);
                dc.Pop();dc.Pop();
            });
            return b;
        }
        static Box Fenced(string left,Box arg,string right,double em,bool paired=false)
        {
            double h=Math.Max(1.02*em,2*Math.Max(arg.Above-em*Axis,arg.Below+em*Axis)+.18*em);
            if(h>4500)throw new FormatException("括号超出预览范围。");
            var b=new Box();
            if(arg.Markup!=null){
                if(left=="{" && right==".")b.Markup=LeftBraceGroup(arg.Markup,paired);
                if(b.Markup==null)b.Markup="<mrow>"+FenceXml(left)+arg.Markup+FenceXml(right)+"</mrow>";
            }
            if(left!="."&&left!="")b.At(Letter(left,em,false,h),0,0);
            b.At(arg,b.Right+(left=="."?0:.06*em),0);
            if(right!="."&&right!="")b.At(Letter(right,em,false,h),b.Right+.06*em,0);
            return b;
        }
        static Box Decorate(string name,Box arg,double em)
        {
            var b=new Box();
            if(arg.Markup!=null)b.Markup=AccentXml(name,arg.Markup);
            double width=Math.Max(.55*em,arg.Right+.06*em);
            b.Center(arg,width,0);
            double top=-arg.Above-.10*em,stroke=em*.048;
            if(Listed(name,"vec overrightarrow overleftarrow overleftrightarrow"))
            {
                top-=.065*em;
                b.Stroke(0,top,width,top,stroke);
                if(name!="overleftarrow")
                {
                    b.Stroke(width-.16*em,top-.105*em,width,top,stroke);
                    b.Stroke(width-.16*em,top+.105*em,width,top,stroke);
                }
                if(name=="overleftarrow"||name=="overleftrightarrow")
                {
                    b.Stroke(.16*em,top-.105*em,0,top,stroke);
                    b.Stroke(.16*em,top+.105*em,0,top,stroke);
                }
            }
            else if(name=="bar"||name=="overline")b.Stroke(0,top,width,top,stroke);
            else if(name=="underline")b.Stroke(0,arg.Below+.10*em,width,arg.Below+.10*em,stroke);
            else if(name=="hat"||name=="widehat")
            {
                b.Stroke(0,top,width/2,top-.135*em,stroke);
                b.Stroke(width/2,top-.135*em,width,top,stroke);
            }
            else if(Listed(name,"dot ddot dddot"))
            {
                int count=name=="dot"?1:name=="ddot"?2:3;
                double radius=.055*em;
                b.Above=Math.Max(b.Above,2*radius-top);
                b.Draws.Add((dc,l,y)=>{
                    for(int i=0;i<count;i++)
                    {
                        double cx=l+width/2+.185*em*(i-(count-1)*.5);
                        dc.DrawEllipse(Ink,null,new Point(cx,y+top-radius),radius,radius);
                    }
                });
            }
            else
            {
                var a=Letter("~",.85*em,false,.12*em);
                b.Center(a,width,top+Axis*.85*em-.06*em);
            }
            return b;
        }
        sealed class Reader
        {
            readonly string tex;
            int p,depth,nodes;
            string style="";
            readonly bool export,paired;
            internal Reader(string source,bool export=false,bool paired=false){tex=source;this.export=export;this.paired=paired;}
            static FormatException Invalid(){return new FormatException("当前语法暂不支持本地预览。");}
            void Enter()
            {
                if(++depth>48 || ++nodes>1400)throw new FormatException("公式过于复杂，请分段预览。");
            }
            static double Small(double em){return Math.Max(5,em*.72);}
            void Skip(){while(p<tex.Length && char.IsWhiteSpace(tex[p]))p++;}
            bool Starts(string s)
            {
                return p+s.Length<=tex.Length && string.CompareOrdinal(tex,p,s,0,s.Length)==0 &&
                    (s[0]!='\\'||!char.IsLetter(s[s.Length-1])||p+s.Length==tex.Length||!Ascii(tex[p+s.Length]));
            }
            bool Eat(string s)
            {
                Skip();
                if(!Starts(s))return false;
                p+=s.Length;return true;
            }
            static bool Ascii(char c){return (c>='a'&&c<='z')||(c>='A'&&c<='Z');}
            string Control()
            {
                if(p==tex.Length||tex[p++]!='\\'||p==tex.Length)throw Invalid();
                int from=p;
                if(!Ascii(tex[p]))p++;
                else while(p<tex.Length&&Ascii(tex[p]))p++;
                return tex.Substring(from,p-from);
            }
            string Literal()
            {
                if(!Eat("{"))throw Invalid();
                var text=new StringBuilder();
                while(p<tex.Length&&tex[p]!='}')
                {
                    char c=tex[p++];
                    if(c=='{')throw Invalid();
                    if(c=='\\')
                    {
                        if(p>=tex.Length||"%&#_{}$ ".IndexOf(tex[p])<0)throw Invalid();
                        c=tex[p++];
                    }
                    text.Append(c);
                }
                if(!Eat("}"))throw Invalid();
                return text.ToString();
            }
            string Fence()
            {
                Skip();if(p>=tex.Length)throw Invalid();
                if(tex[p]!='\\')return tex[p++].ToString();
                string v;if(!Names.TryGetValue(Control(),out v))throw Invalid();
                return v;
            }
            internal Box ReadAll(double em)
            {
                var root=Sequence(em,"");
                if(root.Right<=0 || root.Above+root.Below<=0 || p!=tex.Length)throw Invalid();
                return root;
            }
            Box Sequence(double em,string stop)
            {
                Enter();
                var b=new Box();
                var xml=export?new StringBuilder():null;
                string last="",saved=style;
                for(;;)
                {
                    Skip();
                    if(p>=tex.Length)break;
                    if(stop=="cell")
                    {
                        if(Starts("&")||Starts(@"\\")||Starts(@"\end"))break;
                    }
                    else if(stop!=""&&Starts(stop))break;
                    if(Eat(@"\displaystyle")||Eat(@"\textstyle"))continue;
                    if(Eat(@"\rm")){style="mathrm";continue;}
                    if(Eat(@"\bf")){style="mathbf";continue;}
                    if(Eat(@"\it")){style="mathit";continue;}
                    string kind;
                    Box core=Atom(em,out kind);
                    if(kind=="space"){
                        if(export)xml.Append("<mspace width=\"").Append((core.Right/em).ToString("0.###",CultureInfo.InvariantCulture)).Append("em\"/>");
                        b.Right=Math.Max(0,b.Right+core.Right);continue;}
                    if(kind=="binary"&&(last==""||last=="binary"||last=="relation"||last=="open"||last=="punct"))kind="unary";
                    bool limits=core.Limits;
                    if(Eat(@"\limits"))limits=true;
                    else if(Eat(@"\nolimits"))limits=false;
                    Box sup=null,sub=null;
                    for(;;)
                    {
                        if(Eat("^")){if(sup!=null)throw Invalid();sup=Argument(Small(em));}
                        else if(Eat("_")){if(sub!=null)throw Invalid();sub=Argument(Small(em));}
                        else if(Eat("'"))
                        {
                            if(sup!=null)throw Invalid();
                            int primes=1;while(Eat("'"))primes++;
                            sup=Letter(new string('′',primes),Small(em));
                            if(export)sup.Markup=TokenXml("mo",new string('′',primes));
                        }
                        else break;
                    }
                    double gap=0;
                    if(last!=""&&last!="open"&&kind!="close"&&kind!="punct")
                    {
                        if(last=="relation"||kind=="relation")gap=.23;
                        else if(last=="binary"||kind=="binary")gap=.17;
                        else if(last=="operator"||kind=="operator"||last=="punct")gap=.10;
                    }
                    var item=Scripts(core,sup,sub,em,limits);
                    if(export){
                        if(item.Markup==null)throw Invalid();
                        xml.Append(item.Markup);
                    }
                    b.At(item,b.Right+em*gap,0);
                    last=kind;
                }
                if(stop!=""&&stop!="cell"&&!Eat(stop))throw Invalid();
                if(export)b.Markup="<mrow>"+xml+"</mrow>";
                style=saved;depth--;
                return b;
            }


            Box Argument(double em)
            {
                string k;
                Box b=Atom(em,out k);
                if(k=="space"||b.Right<=0)throw Invalid();
                return b;
            }
            Box Atom(double em,out string kind)
            {
                Enter();
                var b=Inner(em,out kind);
                depth--;
                return b;
            }
            Box Inner(double em,out string kind)
            {
                Skip();kind="ordinary";
                if(p>=tex.Length)throw Invalid();
                if(Eat("{"))return Sequence(em,"}");
                if(tex[p]!='\\')
                {
                    if("}^_&".IndexOf(tex[p])>=0)throw Invalid();
                    string x=tex[p++].ToString();
                    if(char.IsHighSurrogate(x[0])&&p<tex.Length&&char.IsLowSurrogate(tex[p]))
                        x+=tex[p++].ToString();
                    else if(char.IsSurrogate(x[0]))throw Invalid();
                    return Symbol(x=="-"?"−":x,em,out kind);
                }
                string cmd=Control(),s;
                if(cmd=="left")
                {
                    string l=Fence();Box content=Sequence(em,@"\right");
                    return Fenced(l,content,Fence(),em,paired);
                }
                if(cmd=="begin")return Matrix(Literal(),em);
                if(cmd=="frac"||cmd=="binom")
                {
                    double part=Math.Max(5,em*.91);
                    Box n=Argument(part),d=Argument(part);
                    var f=Fraction(n,d,em,cmd=="frac");
                    return cmd=="binom"?Fenced("(",f,")",em):f;
                }
                if(cmd=="sqrt")
                {
                    Box index=Eat("[")?Sequence(Small(em)*.88,"]"):null;
                    return Root(Argument(em),index,em);
                }
                if(Listed(cmd,"bar hat widehat tilde widetilde dot ddot dddot vec underline overline overrightarrow overleftarrow overleftrightarrow"))
                    return Decorate(cmd,Argument(em),em);
                if(Listed(cmd,"mathrm mathbf mathcal mathit mathsf mathtt mathbb mathscr mathfrak boldsymbol bm"))
                {
                    string before=style;
                    style=(cmd=="mathit" && before=="mathbf" || cmd=="mathbf" && before=="mathit")?"boldsymbol":cmd;
                    Box b=Argument(em);style=before;
                    return b;
                }
                if(Listed(cmd,"text mbox textbf textrm textit operatorname"))
                {
                    if(cmd=="operatorname")kind="operator";
                    var literal=Literal();
                    var label=Letter(literal,em,cmd=="textbf");
                    if(export)label.Markup=TokenXml(cmd=="operatorname"?"mi":"mtext",literal,
                        cmd=="textbf"?"bold":cmd=="textit"?"italic":"normal");
                    return label;
                }
                if(Listed(cmd,"overset stackrel underset"))
                {
                    var label=Argument(Small(em));var basis=Argument(em);
                    return Scripts(basis,cmd=="underset"?null:label,cmd=="underset"?label:null,em,true);
                }
                if(cmd==" "||Listed(cmd,", : ; ! quad qquad enspace thinspace medspace thickspace"))
                {
                    kind="space";
                    return new Box{Right=em*(cmd=="quad"?1:cmd=="qquad"?2:cmd=="!"?-.13:cmd=="enspace"?.5:
                        cmd==","||cmd=="thinspace"?.14:cmd==":"||cmd=="medspace"?.22:.29)};
                }
                if(Listed(cmd,"big Big bigg Bigg bigl bigr Bigl Bigr biggl biggr Biggl Biggr"))
                {
                    var extent=cmd.StartsWith("bigg")?1.95:cmd.StartsWith("Bigg")?2.35:cmd.StartsWith("Big")?1.65:1.3;
                    var delim=Fence();
                    var sized=Letter(delim,em,false,em*extent);
                    if(export)sized.Markup=FenceXml(delim);
                    return sized;
                }
                if(Listed(cmd,"sin cos tan cot sec csc arcsin arccos arctan arccot sinh cosh tanh coth exp log ln lg mod bmod lim limsup liminf inf sup min max gcd arg det dim ker hom Pr deg"))
                {
                    kind="operator";
                    Box fn=Letter(cmd=="bmod"?"mod":cmd=="limsup"?"lim sup":cmd=="liminf"?"lim inf":cmd,em);
                    if(export)fn.Markup=TokenXml("mi",cmd=="bmod"?"mod":cmd=="limsup"?"lim sup":cmd=="liminf"?"lim inf":cmd,"normal");
                    fn.Limits=Listed(cmd,"lim limsup liminf min max inf sup");
                    return fn;
                }
                if(!Names.TryGetValue(cmd,out s))throw Invalid();
                return Symbol(s,em,out kind);
            }

            Box Symbol(string s,double em,out string kind)
            {
                kind="ordinary";
                if("∫∬∭⨌∮∯∰∑∏∐⋂⋃⋁⋀".Contains(s))
                {
                    bool integral="∫∬∭⨌∮∯∰".Contains(s);
                    kind="operator";
                    var op=Letter(s,(integral?1.7:1.35)*em);
                    var result=new Box{Large=integral,Limits=!integral};
                    if(export)result.Markup=TokenXml("mo",s);
                    result.At(op,0,(op.Above-op.Below)/2-Axis*em);
                    return result;
                }
                if("=<>≠≡≥≤⩽⩾≪≫≅≈∼≃≍∝→←↔⇒⇐⇔⟹⟸⟺↦∈∉∋⊂⊃⊆⊇⊊⊋⊥∥≺≻⪅⪆".Contains(s))kind="relation";
                else if("+−±∓×÷⋅∙∗∘⊕⊗⊖⊙∪∩∧∨∖".Contains(s))kind="binary";
                else if("([{⌊⌈⟨".Contains(s))kind="open";
                else if(")]}⌋⌉⟩".Contains(s))kind="close";
                else if(",;:".Contains(s))kind="punct";
                string glyph=Variable(s,style);
                bool heavy=s==glyph&&(style=="mathbf"||style=="boldsymbol"||style=="bm")&&char.IsLetterOrDigit(s[0]);
                var token=Letter(glyph,em,heavy);
                if(export){
                    var tag=char.IsDigit(s,0)?"mn":char.IsLetter(s,0)?"mi":"mo";
                    token.Markup=TokenXml(tag,s,Variant(style));
                }
                return token;
            }
            Box Matrix(string env,double em)
            {
                if(!Listed(env,"matrix smallmatrix pmatrix bmatrix Bmatrix vmatrix Vmatrix cases array aligned split gathered"))throw Invalid();
                if(env=="smallmatrix")em=Small(em);
                string columns=env=="array"?Literal().Replace(" ",""):"";
                foreach(char c in columns)if("lcr".IndexOf(c)<0)throw Invalid();
                var cells=new List<List<Box>>();
                var widths=new double[24];var top=new double[32];var bot=new double[32];
                int rows=0,cols=0;
                for(;;)
                {
                    if(rows>=top.Length)throw Invalid();
                    var row=new List<Box>();cells.Add(row);
                    top[rows]=.66*em;bot[rows]=.19*em;
                    do
                    {
                        if(row.Count>=widths.Length)throw Invalid();
                        var item=Sequence(em,"cell");
                        widths[row.Count]=Math.Max(widths[row.Count],item.Right);
                        top[rows]=Math.Max(top[rows],item.Above);
                        bot[rows]=Math.Max(bot[rows],item.Below);
                        row.Add(item);
                    }while(Eat("&"));
                    rows++;cols=Math.Max(cols,row.Count);
                    if(!Eat(@"\\"))break;
                    Skip();
                    if(Starts("["))throw Invalid(); // Optional row spacing is not matrix content.
                    if(Starts(@"\end"))break;
                }
                if(!Eat(@"\end")||Literal()!=env)throw Invalid();
                var b=new Box();
                double y=0;
                for(int i=0;i<rows;i++)
                {
                    double x=0;y+=top[i];
                    for(int j=0;j<cols;j++)
                    {
                        bool aligned=env=="aligned"||env=="split";
                        char alignment=columns.Length>j?columns[j]:env=="cases"?'l':aligned?(j%2==0?'r':'l'):'c';
                        if(j<cells[i].Count)
                        {
                            Box item=cells[i][j];
                            double extra=widths[j]-item.Right;
                            b.At(item,x+(alignment=='l'?0:alignment=='c'?extra/2:extra),y);
                        }
                        x+=widths[j]+(aligned&&j%2==0?.20:.64)*em;
                    }
                    y+=bot[i]+(i<rows-1?.34:0)*em;
                }
                var centered=new Box();centered.At(b,0,-y*.5-em*Axis);
                if(export){
                    var xml=new StringBuilder("<mtable columnalign=\"");
                    for(int j=0;j<cols;j++){
                        bool aligned=env=="aligned"||env=="split";
                        char align=columns.Length>j?columns[j]:env=="cases"?'l':aligned?(j%2==0?'r':'l'):'c';
                        if(j>0)xml.Append(' ');
                        xml.Append(align=='l'?"left":align=='r'?"right":"center");
                    }
                    xml.Append("\">");
                    foreach(var row in cells){
                        xml.Append("<mtr>");
                        for(int j=0;j<cols;j++)xml.Append("<mtd>").Append(j<row.Count?row[j].Markup:"").Append("</mtd>");
                        xml.Append("</mtr>");
                    }
                    centered.Markup=xml.Append("</mtable>").ToString();
                }
                string pair=env=="cases"?"{.":env=="bmatrix"?"[]":env=="pmatrix"?"()":env=="Bmatrix"?"{}":env=="vmatrix"?"||":env=="Vmatrix"?"‖‖":"";
                return pair==""?centered:Fenced(pair[0].ToString(),centered,pair[1].ToString(),em,paired);
            }
        }
    }
}
