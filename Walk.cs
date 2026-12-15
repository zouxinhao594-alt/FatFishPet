using System;
using System.Windows;

sealed partial class FabricFrame {
    // Landmarks on the 240-unit standing artwork: hem, sole, centre seam,
    // left edge and right edge at calf / ankle / toe. The tail stays behind the boot.
    int hipsStart,hemStart,hip,sole,seam;
    int[] edgeL,edgeR;
    void BindShoes(string outfit){
        switch(outfit){
            case "classic":Shoes(194,228,121,99,141,142,140);break;
            case "claude": Shoes(205,233,121,99,141,140,139);break;
            case "blossom":Shoes(216,230,119,97,142,142,141);break;
            case "rain":   Shoes(191,233,120,96,145,143,141);break;
            case "astral": Shoes(203,232,119,99,138,137,136);break;
            case "berry":  Shoes(206,232,123,101,145,144,142);break;
            case "captain":Shoes(198,232,118,95,139,139,136);break;
            case "garden": Shoes(196,230,120,92,146,141,141);break;
            case "snow":   Shoes(202,234,120,95,142,144,141);break;
            case "beat":   Shoes(189,231,120,95,142,142,142);break;
            default:       Shoes(204,232,120,99,141,141,140);break;
        }
    }
    void Shoes(int start,int end,int center,int left,int top,int middle,int bottom){
        hip=(int)Math.Round(start*h/240.0);sole=(int)Math.Round(end*h/240.0);
        seam=(int)Math.Round(center*w/240.0);
        hipsStart=hip*w;hemStart=hipsStart-w*(h/12);
        edgeL=new int[h];edgeR=new int[h];
        for(int y=hip;y<h;y++){
            double f=Math.Min(1,(y-hip)/(double)(sole-hip));
            double right=f<.5?top+(middle-top)*2*f:middle+(bottom-middle)*(2*f-1);
            edgeL[y]=(int)Math.Round(left*w/240.0);
            edgeR[y]=(int)Math.Round(right*w/240.0);
        }
    }
    uint LegPixel(int x,int y,bool left){
        if(y<hip || y>=h || x<(left?edgeL[y]:seam) || x>=(left?seam:edgeR[y]))return 0;
        return (uint)src[y*w+x];
    }
    static int Over(uint fg,uint bg){
        uint alpha=fg>>24;
        if(alpha==0)return (int)bg;
        if(alpha==255)return (int)fg;
        return (int)(fg+Mix(bg,0,alpha+1));
    }
    void DrawLeg(bool left,double travel,double rise){
        double leg=sole-hip;
        // Under the long dress only the slipper is visible. Translate it
        // behind the hem rather than making a knee out of the toe.
        bool slipper=leg<h*.08;
        rise=Math.Min(rise,leg*.42);
        double shin=.76*leg;
        int start=Math.Max(0,(int)(seam-w*.24)),end=Math.Min(w,(int)(seam+w*.24));
        for(int y=hip;y<h;y++){
            double dy=y-hip;
            double sy=slipper?Math.Max(hip,y+rise):hip+(dy<shin-rise?dy*shin/(shin-rise):dy+rise);
            double bend=slipper?1:Math.Min(1,(sy-hip)/shin);
            double shift=travel*bend*(1.4-.4*bend);
            // Keep the calf's cross-section as it tilts. The ankle and sole
            // translate together, so the shoe retains its original width.
            double width=1+Math.Min(.22,.44*Math.Abs(travel)/leg)*Math.Sin(bend*Math.PI);
            double center=left?(seam+edgeL[y])*.5:(seam+edgeR[y])*.5;
            int iy=(int)sy;uint v=(uint)((sy-iy)*256);
            double sx=center+(start-center-shift)/width;
            for(int x=start;x<end;x++,sx+=1/width){
                int ix=(int)sx;
                uint u=(uint)((sx-ix)*256);
                uint a=Mix(LegPixel(ix,iy,left),LegPixel(ix+1,iy,left),u);
                uint b=Mix(LegPixel(ix,iy+1,left),LegPixel(ix+1,iy+1,left),u);
                int i=y*w+x;
                dst[i]=Over(Mix(a,b,v),(uint)dst[i]);
            }
        }
    }
    public void DrawWalking(string outfit,WalkPose pose,int size,Spring2 locks,Spring2 skirt){
        if(edgeL==null)BindShoes(outfit);
        if(locks==null)Array.Copy(src,dst,src.Length);
        else DrawBody(locks.X,locks.Y,skirt.X,skirt.Y,true);
        for(int y=hip;y<h;y++)Array.Clear(dst,y*w+edgeL[y],edgeR[y]-edgeL[y]);
        DrawLeg(true,pose.LeftX*w/size,pose.LeftUp*h/size);
        DrawLeg(false,pose.RightX*w/size,pose.RightUp*h/size);
        Image.WritePixels(new Int32Rect(0,0,w,h),dst,w*4,0);
    }
}

// One pair of small side steps. All body and foot offsets use the same distance
// as the window, so a planted shoe stays put until the other shoe touches down.
struct WalkPose {
    public bool Active;
    public double LeftX,RightX,LeftUp,RightUp,Lean,Bob,Sway,Stretch,Vx,Vy;
    public int Contacts;
}

sealed class WalkPath {
    readonly Point origin,goal;
    readonly double dx,dy,length,accel,speed,step;
    readonly int count;
    double elapsed;
    public double Duration {get;private set;}
    public double Distance {get;private set;}
    public bool Done {get{return elapsed>=Duration;}}
    public Point Position {get{return Done?goal:new Point(origin.X+dx*Distance,origin.Y+dy*Distance);}}
    public WalkPose Pose {get;private set;}

    public WalkPath(Point from,Point to,double pace,int size){
        origin=from;goal=to;
        Vector delta=to-from;
        length=delta.Length;
        if(length<.5)return;
        dx=delta.X/length;dy=delta.Y/length;
        // A smaller pet takes shorter, slightly quicker steps.
        double stride=size*.071;
        count=Math.Max(2,2*(int)Math.Ceiling(length/(2*stride)));
        step=length/count;
        speed=Math.Min(Math.Max(1,pace)*.49*Math.Sqrt(size/204.0),step*5.1);
        accel=Math.Min(.29,length/speed);
        Duration=length/speed+accel;
    }

    static double Ease(double u){return u*u*(3-2*u);}
    double RampDistance(double seconds){
        double u=seconds/accel;
        return speed*accel*u*u*u*(1-u*.5);
    }
    public void Advance(double seconds,int size){
        elapsed=Math.Min(Duration,elapsed+Math.Max(0,seconds));
        if(Done){Distance=length;Pose=new WalkPose();return;}
        double remaining=Duration-elapsed;
        Distance=elapsed<accel?RampDistance(elapsed):
            remaining<accel?length-RampDistance(remaining):speed*(elapsed-accel*.5);
        double phase=Math.Min(count-.0000001,Distance/step);
        int contacts=(int)phase;
        double u=phase-contacts;
        bool opening=(contacts%2)==0;
        double weight=Ease(Math.Min(1,Math.Min(elapsed,remaining)/accel));
        double strength=Math.Min(1,step/(size*.069));
        double swing=Ease(u);
        double lift=Math.Sin(Math.PI*u);
        lift*=lift;
        double side=dx<0?-1:1;
        double lead=opening?2*swing-u:1-u;
        double trail=opening?u:1+u-2*swing;
        double reach=step*(.23+.77*Math.Abs(dx));
        double separation=opening?swing:1-swing;
        double bob=size*strength*(.009*lift-.015*separation*separation);
        double rise=size*.042*strength*lift;
        double sway=(opening?-1:1)*Math.Sin(Math.PI*u)*strength;
        // Transfer the weight to the supporting leg before bringing the feet together.
        double shift=side*sway*size*.008;
        double lean=dx*2.25*weight+side*sway*1.6;
        double left=-(side>0?trail:lead)*reach-shift;
        double right=(side>0?lead:trail)*reach-shift;
        bool leftAir=opening==(side<0);
        double angle=lean*Math.PI/180;
        Pose=new WalkPose{
            Active=true,Contacts=contacts,LeftX=left,RightX=right,
            LeftUp=(leftAir?rise:0)-bob+angle*(left-size*.042),
            RightUp=(leftAir?0:rise)-bob+angle*(right+size*.042),
            Vx=speed*dx*weight,Vy=speed*dy*weight,
            Lean=lean,Sway=shift,Bob=-bob,Stretch=(lift-.45)*.014*weight
        };
    }
}

partial class Pet {
    WalkPath route;
    WalkPose stridePose;
    int lastFootfall;

    void StopWalking(){
        route=null;walking=false;walkOnArrive=null;
        stridePose=new WalkPose();
    }
    Action StrollAction(){
        // A menu can stay open past the end of a route. A stale Stop must
        // never start a new stroll or cancel a different trip.
        var selected=route;
        return delegate{if(route==selected)ManualStroll();};
    }
    void ManualStroll(){
        if(busy || playing || drag || gliding)return;
        if(walking){
            CancelLife();Save();Pose(4,.6);Say("歇一小会儿。",2);
            return;
        }
        if(editor.IsVisible && !String.IsNullOrWhiteSpace(input.Text)){
            Say("先把草稿发出去，再陪你散步。",3);return;
        }
        if(!IsVisible)Restore();
        CancelLife();CloseChat();StopPlay();sleep=false;
        Rect area=SystemParameters.WorkArea;
        double room=area.Width-Width,here=Left-area.Left;
        double side=here<room*.5?1:-1;
        double distance=Math.Min(prefs.size*1.25,Math.Max(0,side>0?room-here:here));
        lifeMode="stroll";
        StartWalk(Left+side*distance,Top,122,delegate{
            lifeMode="";Pose(4,.7);nextLifeAt=Now+random.Next(28,48);
        });
    }
    bool StepWalk(double dt,ref int spriteId,ref double x,ref double y,ref double leanAngle,ref double stretch){
        route.Advance(dt,prefs.size);
        Point here=route.Position;
        Left=here.X;Top=here.Y;
        if(route.Done){
            var arrived=walkOnArrive;
            StopWalking();
            Clamp();Save();
            if(arrived!=null)arrived();
            return false;
        }
        stridePose=route.Pose;
        spriteId=4;
        x=stridePose.Sway;y=stridePose.Bob;
        leanAngle=stridePose.Lean;stretch=stridePose.Stretch;
        int beat=stridePose.Contacts/4;
        if(beat>lastFootfall){
            lastFootfall=beat;
            if(prefs.effects)Burst(Width*.5-Math.Sign(stridePose.Vx)*prefs.size*.07,Height-20,"○",1);
        }
        return true;
    }
}
