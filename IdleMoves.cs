using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

partial class Pet {
    struct IdleKey {
        public readonly double Time,X,Y,Lean,Squash;
        public readonly int Pose;
        public IdleKey(double time,int pose,double x,double y,double lean,double squash){
            Time=time;Pose=pose;X=x;Y=y;Lean=lean;Squash=squash;
        }
    }
    // Seconds, outfit pose, horizontal and vertical travel (% of height), angle, squash (%).
    static IdleKey At(double t,int pose,double x=0,double y=0,double lean=0,double squash=0){
        return new IdleKey(t,pose,x,y,lean,squash);
    }
    static readonly Dictionary<string,IdleKey[]> gestures=new Dictionary<string,IdleKey[]>{
        {"butterfly",new[]{At(0,4),At(.40,8,-2,0,-4),At(1.0,8,-4,-1,-7),
            At(1.55,4,0,-2),At(2.05,11,4,-2,6),At(2.35,9,5,2,3,-4),
            At(2.62,10,7,-8,5,3),At(2.92,9,7,1,4,-3),At(3.42,1,4,0,3),At(3.85,4),At(4.1,4)}},
        {"toeTap",new[]{At(0,4),At(.32,8,-3,0,-4),At(.53,8,-4,-2,-5),
            At(.73,4,-2,1,0,-2),At(1.02,11,3,-2,5),At(1.22,4,1,1,0,-2),
            At(1.50,8,-3,-2,-5),At(1.71,4,-1,1,0,-2),At(2.02,11,3,-2,5),At(2.36,4),At(2.6,4)}},
        {"bookNod",new[]{At(0,4),At(.38,12),At(.95,12,0,0,-2),At(1.42,13,1,2,5,-3),
            At(1.76,13,2,3,8,-4),At(1.96,12,0,-2,-3,2),At(2.34,12,0,0,1),
            At(3.15,13,0,1,2,-1),At(3.55,12),At(3.90,4),At(4.1,4)}},
        {"doubleHop",new[]{At(0,4),At(.36,9,0,2,0,-5),At(.54,10,-2,-5,-3,2),
            At(.78,9,-3,2,-2,-4),At(1.14,9,-3,3,0,-7),At(1.45,10,2,-12,4,4),
            At(1.78,9,4,2,2,-5),At(2.07,15,3,-1,-2,1),At(2.45,4),At(2.6,4)}},
        {"listen",new[]{At(0,4),At(.52,4,-1,0,-5),At(.92,4,-2,1,-10),At(1.40,5,-2,1,-10),
            At(1.72,5,-2,2,-8,-2),At(2.00,4,0,-1,-3),At(2.45,15,1,-2,5,1),
            At(2.98,15,1,0,3),At(3.32,4),At(3.60,4)}},
        {"lookOver",new[]{At(0,4),At(.42,9,0,1,0,-3),At(.88,7,-1,-6,-3,3),
            At(1.33,8,-4,-6,-6,3),At(1.89,7,0,-6,0,3),At(2.40,11,4,-6,6,3),
            At(2.80,7,2,-4,2,2),At(3.12,4,0,1,0,-2),At(3.45,4)}},
        {"balance",new[]{At(0,4),At(.62,11,4,-1,8),At(1.10,11,6,-2,13),
            At(1.40,8,-3,-1,-8),At(1.73,11,2,0,5),At(2.02,8,-1,0,-3),
            At(2.38,15,0,0,1),At(2.78,4)}},
        {"bow",new[]{At(0,4),At(.34,15,0,-1),At(.85,5,0,3,2,-6),At(1.18,5,0,4,3,-8),
            At(1.62,5,0,4,3,-8),At(2.02,4,0,-1,0,2),At(2.30,1,0,0,-2),At(2.68,4)}}
    };
    readonly List<string> idleBag=new List<string>();
    string lastIdle;
    IdleKey[] gesture;
    double gestureRate=1;
    string NextIdleMove(){
        if(idleBag.Count==0){
            idleBag.AddRange(new[]{"read","stretch","snack","dance","nap","wave"});
            idleBag.AddRange(gestures.Keys);
            for(int i=idleBag.Count-1;i>0;i--){
                int j=random.Next(i+1);
                string swap=idleBag[i];idleBag[i]=idleBag[j];idleBag[j]=swap;
            }
            int last=idleBag.Count-1;
            if(idleBag[last]==lastIdle){
                int other=random.Next(last);
                idleBag[last]=idleBag[other];idleBag[other]=lastIdle;
            }
        }
        int index=idleBag.Count-1;
        lastIdle=idleBag[index];
        idleBag.RemoveAt(index);
        return lastIdle;
    }
    void PerformRandomIdle(){
        if(busy || playing || drag || gliding || mic!=null || decoding)return;
        BeginMove(NextIdleMove(),false);
    }
    void InterruptIdle(){
        if(activity=="" || music!=null || (!automatic && gesture==null))return;
        activity="";
        until=0;
        nextIdle=Now+7;
        idleButterfly.Visibility=Visibility.Collapsed;
    }
    void SetIdleEnabled(bool enabled){
        prefs.idle=enabled;
        if(!enabled && automatic)InterruptIdle();
        Save();
    }

    void SampleGesture(double age,ref int pose,ref double x,ref double y,ref double leanAngle,ref double squash){
        int i=1;
        while(i<gesture.Length-1 && age>=gesture[i].Time)i++;
        var a=gesture[i-1];
        var b=gesture[i];
        double u=Ramp(a.Time,b.Time,age);
        double scale=prefs.size*.01;
        x=scale*(a.X+(b.X-a.X)*u);
        leanAngle=a.Lean+(b.Lean-a.Lean)*u;
        squash=.01*(a.Squash+(b.Squash-a.Squash)*u);
        // A jump slows at the top and accelerates into the landing.
        double vertical=u;
        if(a.Pose==10 || b.Pose==10){
            double phase=ClampVal((age-a.Time)/(b.Time-a.Time),0,1);
            vertical=b.Pose==10?phase*(2-phase):phase*phase;
            double poseChange=b.Pose==10?.16:.86;
            pose=vertical<poseChange?a.Pose:b.Pose;
        }else{
            pose=u<.5?a.Pose:b.Pose;
        }
        y=scale*(a.Y+(b.Y-a.Y)*vertical);
        if(beat==i)return;
        beat=i;
        if(activity=="toeTap" && (a.Pose==8 || a.Pose==11) && b.Pose==4){
            Burst(Width*.5+(a.Pose==8?-1:1)*prefs.size*.25,Height-prefs.size*.17,"♪",1);
        }else if(activity=="bookNod" && a.Pose==13 && b.Pose==13){
            Burst(Width*.5+prefs.size*.31,Height-prefs.size*.73,"z",2);
        }else if(activity=="listen" && a.Pose==4 && b.Pose==5){
            Burst(Width*.5-prefs.size*.39,Height-prefs.size*.68,"♪",2);
        }else if(activity=="doubleHop" && b.Pose==10){
            Burst(Width*.5+x,Height-prefs.size*.15,"✦",3);
        }else if(activity=="bow" && a.Pose==1){
            Burst(Width*.5+prefs.size*.32,Height-prefs.size*.66,"♥",2);
        }
    }

    sealed class Butterfly : FrameworkElement {
        static readonly Geometry wings=Geometry.Parse("M 0,0 C -4,-13 -16,-12 -12,-3 Q -11,1 -5,2 C -12,3 -10,12 -4,8 Q -1,6 0,2 Q 2,8 6,8 C 13,8 10,2 5,1 C 17,-1 15,-13 8,-10 Q 2,-9 0,0 Z");
        static readonly SolidColorBrush gold=Brush("#FFCE75"),ink=Brush("#80544A");
        static readonly Pen outline=new Pen(ink,1.15);
        readonly MatrixTransform placement=new MatrixTransform();
        static Butterfly(){wings.Freeze();gold.Freeze();ink.Freeze();outline.Freeze();}
        public Butterfly(){
            Width=32;Height=28;HorizontalAlignment=HorizontalAlignment.Left;VerticalAlignment=VerticalAlignment.Top;
            IsHitTestVisible=false;Visibility=Visibility.Collapsed;RenderTransform=placement;
        }
        protected override void OnRender(DrawingContext dc){
            dc.PushTransform(new TranslateTransform(16,14));
            dc.DrawGeometry(gold,outline,wings);
            dc.DrawEllipse(ink,null,new Point(0,0),1.3,5);
            dc.Pop();
        }
        public void Fly(double age,double width,double height,double size){
            Visibility=Visibility.Visible;
            double progress=Ramp(.08,3.65,age);
            double x=width*.5+size*(-.48+.96*progress);
            double y=height-6-size*(.65+.42*Math.Sin(progress*Math.PI)+.05*Math.Sin(age*6));
            double scale=size/268.0;
            var m=Matrix.Identity;
            m.Translate(-16,-14);
            m.Scale(scale*(.30+.70*Math.Abs(Math.Cos(age*12))),scale);
            m.Rotate(-12+18*Math.Sin(age*4));
            m.Translate(x,y);placement.Matrix=m;
            Opacity=Ramp(0,.30,age)*(1-Ramp(3.28,3.85,age));
        }
    }
    readonly Butterfly idleButterfly=new Butterfly();
}
