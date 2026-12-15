using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Paint=System.Windows.Media.Brush;

partial class Pet {
    // Keep the prop in the same visual as the sprite. All drag, size and spring transforms
    // then apply once to both, and no extra layer intercepts clicks.
    sealed class SingerImage : Image {
        string skin;
        SongStep step;
        bool decorations;
        public bool HasMic {get{return skin!=null;}}
        public void LowerMic(){
            if(skin==null)return;
            skin=null;
            InvalidateVisual();
        }
        public void Perform(string id,SongStep next,bool effects){
            if(skin==id && step.Pose==next.Pose && decorations==effects && Math.Abs(next.Time-step.Time)<.03)return;
            step=next;skin=id;decorations=effects;InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc){
            base.OnRender(dc);
            if(skin==null || Source==null || RenderSize.Width<=0 || RenderSize.Height<=0)return;
            double size=Math.Max(RenderSize.Width,RenderSize.Height);
            double factor=size/208;
            var box=new Rect((208-RenderSize.Width/factor)*.5,(208-RenderSize.Height/factor)*.5,
                             RenderSize.Width/factor,RenderSize.Height/factor);
            dc.PushTransform(new ScaleTransform(factor,factor));
            dc.PushTransform(new TranslateTransform(-box.X,-box.Y));
            var design=MicDesign.For(skin);
            if(decorations)design.Notes(dc,step);
            bool raised=step.Pose==7 || step.Pose==15;
            Point hand=design.Grip(step.Pose);
            double angle=step.Pose==4?22:raised?-106:57;
            double reach=step.Pose==4?29:raised?29:23;
            if(skin=="classic" && step.Pose==15){angle=-73;reach=18;}
            if(skin=="classic" && step.Pose==7)angle=-120;
            dc.PushTransform(new TranslateTransform(hand.X,hand.Y));
            dc.PushTransform(new RotateTransform(angle+step.Angle));
            dc.PushTransform(new TranslateTransform(0,-reach));
            dc.DrawDrawing(design.Drawing);
            dc.Pop();dc.Pop();dc.Pop();
            // Repaint only the fingers above the shaft. Keep all detail from the current
            // outfit, including snow mittens and the drummer's gloves.
            dc.PushClip(design.GripMask(step.Pose));
            dc.DrawImage(Source,box);
            dc.Pop();dc.Pop();dc.Pop();
        }
    }

    sealed class MicDesign {
        // Hand centres in a 208 square, measured per outfit for heart, rest, belt and cheer.
        static readonly Dictionary<string,MicDesign> all=new Dictionary<string,MicDesign>{
            {"classic",new MicDesign("classic","潮汐鲸尾","#2466C6","#74EBFF",106,127,106,127,151,85,128,104)},
            {"claude",new MicDesign("claude","日晷铜麦","#AE4826","#FFD079",105,121,106,158,161,97,154,99)},
            {"blossom",new MicDesign("blossom","海棠花铃","#CB416F","#FFAFC8",102,119,103,147,157,98,151,99)},
            {"rain",new MicDesign("rain","蛙鸣雨滴","#269652","#CEFF58",104,120,103,153,156,100,151,101)},
            {"astral",new MicDesign("astral","弯月星杖","#573294","#FFD568",103,119,104,155,156,97,152,98)},
            {"berry",new MicDesign("berry","草莓奶油","#CC2047","#FF88A2",107,121,106,154,157,98,152,100)},
            {"captain",new MicDesign("captain","金锚船钟","#173F80","#FFC553",103,117,103,151,155,96,150,98)},
            {"garden",new MicDesign("garden","向阳花盘","#986028","#FFBB2C",104,121,104,152,157,100,152,99)},
            {"snow",new MicDesign("snow","冰晶雪绒","#6860BC","#9DEFFF",104,124,104,150,157,95,154,96)},
            {"beat",new MicDesign("beat","霓虹闪电","#3B2675","#FF3FAF",104,118,104,154,157,99,153,99)}
        };
        public static MicDesign For(string skin){
            MicDesign result;
            return all.TryGetValue(skin,out result)?result:all["classic"];
        }
        readonly string id;
        public readonly string Name;
        readonly Point[] hands=new Point[4];
        readonly Geometry[] masks=new Geometry[4];
        readonly SolidColorBrush dark,light,ink=Brush("#292043");
        readonly Pen outline,thin;
        readonly DrawingGroup drawing=new DrawingGroup();
        public Drawing Drawing {get{return drawing;}}
        static readonly Geometry note=Frozen("M -1,3 L -1,-8 7,-10 7,-6 1,-4 1,5 C 1,10 -8,11 -8,6 Q -8,2 -1,3 Z");
        static Geometry Frozen(string path){var g=Geometry.Parse(path);g.Freeze();return g;}
        static int Slot(int pose){return pose==2?0:pose==4?1:pose==7?2:3;}
        public Point Grip(int pose){return hands[Slot(pose)];}
        public Geometry GripMask(int pose){return masks[Slot(pose)];}
        MicDesign(string key,string name,string a,string b,params int[] coords){
            id=key;Name=name;
            dark=Brush(a);light=Brush(b);
            outline=LinePen(ink,1.85);thin=LinePen(ink,1.1);
            for(int i=0;i<4;i++){
                var p=hands[i]=new Point(coords[i*2],coords[i*2+1]);
                if(i>=2 || i==1)masks[i]=new EllipseGeometry(p,id=="snow"?8:6.1,id=="snow"?7:5.7);
                else{
                    var pair=new GeometryGroup();
                    pair.Children.Add(new EllipseGeometry(new Point(p.X-6,p.Y+1),5.4,6.1));
                    pair.Children.Add(new EllipseGeometry(new Point(p.X+6,p.Y+1),5.4,6.1));
                    masks[i]=pair;
                }
                masks[i].Freeze();
            }
            using(var dc=drawing.Open())Draw(dc);
            drawing.Freeze();
        }
        static Pen LinePen(Paint fill,double width){
            var p=new Pen(fill,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            p.Freeze();return p;
        }
        static void Shape(DrawingContext c,Paint fill,Pen line,string d){c.DrawGeometry(fill,line,Geometry.Parse(d));}
        static void Oval(DrawingContext c,Paint fill,Pen line,double x,double y,double rx,double ry){
            c.DrawEllipse(fill,line,new Point(x,y),rx,ry);
        }
        static void Box(DrawingContext c,Paint fill,Pen line,double x,double y,double w,double h,double radius){
            c.DrawRoundedRectangle(fill,line,new Rect(x,y,w,h),radius,radius);
        }
        static LinearGradientBrush Shine(SolidColorBrush a,SolidColorBrush b){
            var paint=new LinearGradientBrush(a.Color,b.Color,0);
            paint.GradientStops.Add(new GradientStop(b.Color,.26));
            paint.GradientStops.Add(new GradientStop(a.Color,.84));
            return paint;
        }
        void Mesh(DrawingContext c,double radius,Paint face){
            Oval(c,face,outline,0,0,radius,radius);
            var thread=LinePen(Brush("#86261D4B"),.92);
            c.PushClip(new EllipseGeometry(new Point(),radius-.8,radius-.8));
            for(int i=-16;i<=16;i+=4){
                c.DrawLine(thread,new Point(i-8,-13),new Point(i+8,13));
                c.DrawLine(thread,new Point(i+8,-13),new Point(i-8,13));
            }
            c.Pop();
            Shape(c,null,LinePen(Brush("#E7FFFFFF"),2.3),"M -7,-3 Q -6,-7 -2,-8");
        }
        void Petals(DrawingContext c,int count,double radius,double w,double h,Paint fill){
            for(int i=0;i<count;i++){
                c.PushTransform(new RotateTransform(360.0*i/count));
                Oval(c,fill,thin,0,-radius,w,h);
                c.Pop();
            }
        }
        void Draw(DrawingContext c){
            var gold=Brush("#FFCA54");var cream=Brush("#FFF3D6");var mint=Brush("#79E7B2");
            var metal=Shine(dark,light);
            var chrome=Shine(Brush("#7A8BAD"),Brush("#F2FFFF"));
            Shape(c,metal,outline,"M -5.9,8 L 5.9,8 4.1,40 Q 4,43 0,43 Q -4,43 -4.1,40 Z");
            Box(c,ink,null,-3.5,27,7,10,2);
            Box(c,light,null,-1.7,29,3.4,4,1);
            Box(c,light,thin,-4.7,38,9.4,3.6,1.3);
            Box(c,cream,outline,-7.1,9,14.2,5.5,2.4);
            switch(id){
                case "classic":
                    Mesh(c,11.8,Shine(dark,Brush("#CAFBFF")));
                    Shape(c,light,outline,"M 0,12 Q -1,6 -12,6 Q -11,15 0,16 Q 11,15 12,6 Q 3,6 0,12 Z");
                    Oval(c,Brush("#EAFDFF"),thin,-10,-10,3,3);
                    Oval(c,light,thin,-4,-14,2,2);
                    break;
                case "claude":
                    Box(c,metal,outline,-11,-14,22,26,8);
                    for(int y=-8;y<=5;y+=4){
                        Box(c,ink,null,-8,y,6.5,2.4,1.2);Box(c,ink,null,1.5,y,6.5,2.4,1.2);
                    }
                    Shape(c,null,LinePen(ink,4),"M -14,0 Q -15,16 0,16 Q 15,16 14,0");
                    Shape(c,null,LinePen(light,2),"M -14,0 Q -15,16 0,16 Q 15,16 14,0");
                    Oval(c,gold,thin,0,11,3.5,3.5);
                    break;
                case "blossom":
                    Mesh(c,11.5,Shine(dark,Brush("#FFE0EA")));
                    Shape(c,mint,thin,"M 0,11 L -13,7 -11,14 -15,19 0,15 13,20 11,14 14,7 Z");
                    c.PushTransform(new TranslateTransform(0,12));
                    Petals(c,5,4.4,3.4,4.0,light);
                    Oval(c,gold,thin,0,0,2.7,2.7);c.Pop();
                    break;
                case "rain":
                    Mesh(c,11.6,metal);
                    foreach(int x in new[]{-7,7}){
                        Oval(c,light,outline,x,-9,5.2,5.4);
                        Oval(c,Brushes.White,null,x,-9,4,4);
                        Oval(c,ink,null,x,-9,2.45,3);
                        Oval(c,Brushes.White,null,x-1,-10,1,1);
                    }
                    Shape(c,null,LinePen(ink,1.7),"M -4,1 Q 0,6 4,1");
                    Box(c,Brush("#56D7FE"),thin,-6,9,12,4,1.5);
                    break;
                case "astral":
                    Mesh(c,11.5,Shine(dark,Brush("#B385FF")));
                    Shape(c,gold,thin,"M -2,-14 A 14,14 0 1 0 13,4 A 12,12 0 0 1 -2,-14 Z");
                    Shape(c,cream,null,"M 4,-11 L 5.6,-6 11,-4 5.6,-2 4,3 2,-2 -3,-4 2,-6 Z");
                    Shape(c,light,thin,"M 0,9 L 5,14 0,20 -5,14 Z");
                    break;
                case "berry":
                    Shape(c,metal,outline,"M 0,12 C -6,10 -18,-5 -10,-10 Q -7,-13 0,-10 Q 15,-14 12,-2 C 11,3 4,12 0,12 Z");
                    for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)
                        if(i<1 || j==0)Oval(c,cream,null,5.5*j+i,5*i,1.05,1.7);
                    Shape(c,Brush("#75D96F"),thin,"M 0,-11 Q -4,-16 -12,-13 L -7,-10 -12,-6 -3,-8 0,-4 3,-9 11,-7 7,-11 10,-15 3,-13 2,-17 -1,-17 Z");
                    Box(c,cream,thin,-7,10,14,4.7,2);
                    break;
                case "captain":
                    Box(c,dark,outline,-11,-13,22,25,9);
                    Box(c,gold,thin,-12,-9,24,3.1,1.4);
                    Oval(c,null,LinePen(cream,1.8),0,-3,2.1,2.1);
                    Shape(c,null,LinePen(cream,1.95),"M 0,-1 L 0,7 M -3,1 L 3,1 M -7,3 Q 0,12 7,3 M -7,3 L -4,3 M 7,3 L 4,3");
                    Box(c,gold,thin,-9,9,18,4,1.5);
                    break;
                case "garden":
                    Shape(c,Brush("#7CD064"),thin,"M 0,17 Q -10,3 -15,10 Q -13,19 0,18 Q 15,19 15,9 Q 7,8 0,17 Z");
                    Petals(c,11,10.6,3.8,5.1,light);
                    Mesh(c,8.8,Shine(Brush("#6A331E"),Brush("#E4A45A")));
                    break;
                case "snow":
                    Shape(c,metal,outline,"M 0,-15 L 12,-8 12,6 0,13 -12,6 -12,-8 Z");
                    for(int n=0;n<6;n++){
                        c.PushTransform(new RotateTransform(n*60));
                        Shape(c,null,LinePen(Brushes.White,1.8),"M 0,0 L 0,-10 M -3,-7 L 0,-4 3,-7");c.Pop();
                    }
                    for(int x=-6;x<=6;x+=6)Oval(c,Brush("#EEF7FF"),thin,x,11,4,3.5);
                    break;
                case "beat":
                    Box(c,ink,outline,-11,-14,22,26,6);
                    Box(c,null,LinePen(light,1.65),-9.4,-12.3,18.8,22,5);
                    Shape(c,Brush("#71FAFF"),null,"M 0,-10 L 7,-10 1,-2 6,-2 -5,8 -2,1 -7,1 Z");
                    Box(c,light,thin,-8,10,16,4,1.7);
                    Box(c,Brush("#6EF5FF"),thin,-5,15,10,3,1.1);
                    break;
            }
        }
        public void Notes(DrawingContext c,SongStep s){
            if(s.Power<.15)return;
            var motif=LookFor(id);
            for(int i=0;i<3;i++){
                double u=(s.Time*.72+i/3.0)%1,side=i==1?1:-1;
                double x=104+side*(72+9*Math.Sin(u*3.14)+5*Math.Sin(s.Time*2+i));
                double y=117-88*u;
                c.PushOpacity(Math.Sin(Math.PI*u)*(.38+.62*s.Power));
                c.PushTransform(new TranslateTransform(x,y));
                c.PushTransform(new RotateTransform(18*Math.Sin(u*5+i)));
                double scale=(i==2?6.5:.85)*(.6+.5*s.Power);
                c.PushTransform(new ScaleTransform(scale,scale));
                var shape=i==2?motif.Shape:note;
                c.DrawGeometry(null,LinePen(Brushes.White,i==2?.42:3.8),shape);
                c.DrawGeometry(i==1?light:motif.Color,null,shape);
                c.Pop();c.Pop();c.Pop();c.Pop();
            }
        }
    }
}
