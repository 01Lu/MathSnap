using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MathSnap
{
    internal sealed partial class CaptureOverlay
    {
        const int West=1,East=2,North=4,South=8,MoveBox=16;
        Rectangle startRect,toolbar;
        int handle,pressed,hovered;
        internal string ConfirmLabel="确认识别";
        internal Rectangle SelectionBounds {get{return selection;}}
        internal Rectangle ActionBounds {get{return toolbar;}}
        static int Clamp(int n,int min,int max){return Math.Max(min,Math.Min(n,max));}

        int Hit(Point p)
        {
            var r=selection;
            if(r.IsEmpty)return 0;
            int pad=(int)Math.Ceiling(7*lastScale);
            if(!Rectangle.Inflate(r,pad,pad).Contains(p))return 0;
            // Leave the center draggable even on a tiny formula.
            int dx=Math.Abs(p.X-r.Left),ex=Math.Abs(p.X-r.Right);
            int dy=Math.Abs(p.Y-r.Top),ey=Math.Abs(p.Y-r.Bottom);
            int x=Math.Min(dx,ex)<=Math.Min(pad,r.Width/3)||p.X<r.Left||p.X>r.Right?(dx<ex?West:East):0;
            int y=Math.Min(dy,ey)<=Math.Min(pad,r.Height/3)||p.Y<r.Top||p.Y>r.Bottom?(dy<ey?North:South):0;
            return (x|y)==0?MoveBox:x|y;
        }

        Cursor CursorAt(Point p)
        {
            if(ButtonAt(p)!=0)return Cursors.Hand;
            switch(Hit(p)){
                case MoveBox:return Cursors.SizeAll;
                case West:case East:return Cursors.SizeWE;
                case North:case South:return Cursors.SizeNS;
                case West|North:case East|South:return Cursors.SizeNWSE;
                case East|North:case West|South:return Cursors.SizeNESW;
                default:return Cursors.Cross;
            }
        }

        Rectangle ResizeAt(Point p)
        {
            if(handle==0)return CropAt(p);
            int dx=p.X-anchor.X,dy=p.Y-anchor.Y;
            var r=startRect;
            int w=frozen.Width,h=frozen.Height;
            if(handle==MoveBox)
                return new Rectangle(Clamp(r.Left+dx,0,w-r.Width),Clamp(r.Top+dy,0,h-r.Height),r.Width,r.Height);
            int l=r.Left,t=r.Top,b=r.Bottom,x=r.Right;
            if((handle&West)!=0)l=Clamp(l+dx,0,x-MinimumEdge);
            if((handle&North)!=0)t=Clamp(t+dy,0,b-MinimumEdge);
            if((handle&East)!=0)x=Clamp(p.X>=w-1?w:x+dx,l+MinimumEdge,w);
            if((handle&South)!=0)b=Clamp(p.Y>=h-1?h:b+dy,t+MinimumEdge,h);
            return Rectangle.FromLTRB(l,t,x,b);
        }

        internal static Rectangle ToolbarFor(Rectangle r,Rectangle screen,float scale)
        {
            int w=Math.Min(screen.Width,(int)(194*scale)),h=Math.Min(screen.Height,(int)(42*scale));
            int gap=(int)(11*scale);
            int x=Clamp(r.Right-w,screen.Left,screen.Right-w);
            int y=r.Bottom+gap;
            if(y+h>screen.Bottom)y=r.Top-gap-h;
            if(y<screen.Top){
                y=Clamp(r.Bottom-gap-h,screen.Top,screen.Bottom-h);
                if(r.Right+gap+w<=screen.Right)x=r.Right+gap;
                else if(r.Left-gap-w>=screen.Left)x=r.Left-gap-w;
                else x=Clamp(r.Right-w-gap,screen.Left,screen.Right-w);
            }
            return new Rectangle(x,Clamp(y,screen.Top,screen.Bottom-h),w,h);
        }

        void PlaceToolbar()
        {
            var r=selection;r.Offset(desktop.Location);
            var screen=Screen.FromRectangle(r).Bounds;
            screen.Offset(-desktop.X,-desktop.Y);
            screen=Rectangle.Intersect(screen,new Rectangle(Point.Empty,frozen.Size));
            if(screen.IsEmpty||screen.Width<=0||screen.Height<=0)screen=new Rectangle(Point.Empty,frozen.Size);
            toolbar=ToolbarFor(selection,screen,lastScale);
            hovered=ButtonAt(pointer);
        }
        int ButtonAt(Point p)
        {
            if(!toolbar.Contains(p))return 0;
            return p.X<toolbar.Left+toolbar.Width*2/5?1:2;
        }
        static void FillRounded(Graphics g,Rectangle r,int radius,Color color)
        {
            int n=Math.Min(radius*2,Math.Min(r.Width,r.Height));
            if(n<1)return;
            using(var path=new GraphicsPath())
            using(var brush=new SolidBrush(color)){
                path.AddArc(r.Left,r.Top,n,n,180,90);
                path.AddArc(r.Right-n,r.Top,n,n,270,90);
                path.AddArc(r.Right-n,r.Bottom-n,n,n,0,90);
                path.AddArc(r.Left,r.Bottom-n,n,n,90,90);
                path.CloseFigure();g.FillPath(brush,path);
            }
        }
        void DrawActions(Graphics g,float scale)
        {
            int pad=(int)(5*scale),radius=(int)(8*scale);
            var a=toolbar;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var shadow=Rectangle.Inflate(a,1,1);shadow.Offset(0,1);
            FillRounded(g,shadow,radius,Color.FromArgb(95,28,49,90));
            FillRounded(g,a,radius,Color.White);
            var cancel=new Rectangle(a.X+pad,a.Y+pad,a.Width*2/5-pad*2,a.Height-2*pad);
            var ok=Rectangle.FromLTRB(cancel.Right+pad,a.Top+pad,a.Right-pad,a.Bottom-pad);
            if(hovered==1)FillRounded(g,cancel,radius-2,Color.FromArgb(236,241,252));
            FillRounded(g,ok,radius-2,hovered==2?Color.FromArgb(26,76,220):Blue);
            const TextFormatFlags flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g,"取消",tipFont,cancel,Color.FromArgb(45,62,94),flags);
            TextRenderer.DrawText(g,ConfirmLabel,tipFont,ok,Color.White,flags);
        }
    }
}
