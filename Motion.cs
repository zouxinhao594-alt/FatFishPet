using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

// Displacements in texture pixels at an authored reference width of 256.
sealed class Spring2 {
    public double X,Y;
    double vx,vy;
    readonly double k,d;
    public Spring2(double stiffness,double damping){k=stiffness;d=damping;}
    public void Step(double dt,double x,double y){
        dt=Math.Max(0,Math.Min(.05,dt));
        while(dt>.000001){
            double h=Math.Min(1.0/180,dt); dt-=h;
            vx+=(k*(x-X)-d*vx)*h; vy+=(k*(y-Y)-d*vy)*h;
            X+=vx*h; Y+=vy*h;
        }
    }
    public void Reset(){X=Y=vx=vy=0;}
}

sealed partial class FabricFrame {
    readonly int w,h;
    readonly int[] src,dst;
    readonly byte[] hair,cloth;
    public readonly WriteableBitmap Image;
    static double Ramp(double a,double b,double t){t=Math.Max(0,Math.Min(1,(t-a)/(b-a)));return t*t*(3-2*t);}
    public FabricFrame(BitmapSource original,int pose){
        double scale=Math.Min(1.0,288.0/Math.Max(original.PixelWidth,original.PixelHeight));
        BitmapSource sample=new FormatConvertedBitmap(new TransformedBitmap(original,new ScaleTransform(scale,scale)),PixelFormats.Pbgra32,null,0);
        w=sample.PixelWidth;h=sample.PixelHeight; src=new int[w*h];dst=new int[w*h];hair=new byte[w*h];cloth=new byte[w*h];
        sample.CopyPixels(src,w*4,0);
        // Normalize to each drawing's opaque bounds, including compact sleeping poses.
        int l=w,r=0,t=h,b=0;
        for(int i=0;i<src.Length;i++)if((uint)src[i]>>24>80){int x=i%w,y=i/w;l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);}
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            double nx=(double)(x-l)/Math.Max(1,r-l),ny=(double)(y-t)/Math.Max(1,b-t);
            double side=Math.Abs(nx-.5)*2;
            double strand=Ramp(.32,.67,side)*Ramp(.30,.68,ny)*(1-Ramp(.81,.94,ny));
            double hem=(1-Ramp(.48,.92,side))*Ramp(.54,.78,ny)*(1-Ramp(.88,1.01,ny));
            if(pose==3){strand*=.28;hem*=.16;}
            if(pose==12 || pose==13)hem*=Ramp(.62,.83,ny);
            hair[y*w+x]=(byte)(255*strand); cloth[y*w+x]=(byte)(255*hem*(1-strand));
        }
        Image=new WriteableBitmap(w,h,96,96,PixelFormats.Pbgra32,null);
    }
    // Packed, premultiplied bilinear interpolation keeps the transparent contours clean.
    static uint Mix(uint a,uint b,uint f){
        const uint m=0x00ff00ff; uint g=256-f;
        return ((((a&m)*g+(b&m)*f)>>8)&m) | (((((a>>8)&m)*g+((b>>8)&m)*f))&0xff00ff00);
    }
    public void Draw(double hx,double hy,double cx,double cy){
        DrawBody(hx,hy,cx,cy,false);
        Image.WritePixels(new Int32Rect(0,0,w,h),dst,w*4,0);
    }
    void DrawBody(double hx,double hy,double cx,double cy,bool stepping){
        double k=w/(256.0*255);
        for(int i=0;i<src.Length;i++){
            int a=hair[i],b=cloth[i];if((a|b)==0){dst[i]=src[i];continue;}
            if(stepping && i>=hipsStart){dst[i]=src[i];continue;}
            if(stepping && i>=hemStart)b=b*(hipsStart-i)/(hipsStart-hemStart);
            int xx=(int)((i%w-(a*hx+b*cx)*k)*256),yy=(int)((i/w-(a*hy+b*cy)*k)*256);
            int x=xx>>8,y=yy>>8;
            if(x<0||y<0||x>=w-1||y>=h-1){dst[i]=0;continue;}
            int j=y*w+x;uint u=(uint)(xx&255),v=(uint)(yy&255);
            dst[i]=(int)Mix(Mix((uint)src[j],(uint)src[j+1],u),Mix((uint)src[j+w],(uint)src[j+w+1],u),v);
        }
    }
}

partial class Pet {
    readonly Spring2 strands=new Spring2(110,11),hems=new Spring2(235,17);
    sealed class Outfit {
        public readonly string Id,Title;
        public readonly bool Warm;
        BitmapSource[] dressingFrames,transitionFrames;
        BitmapSource[] frames;

        public Outfit(string id,string title,bool warm,BitmapSource[] initial=null){
            Id=id;Title=title;Warm=warm;frames=initial;
        }
        public BitmapSource[] Frames {get{return frames??(frames=ReadSheet(Id+".png",4,4));}}
        public BitmapSource[] DressingFrames {get{LoadDressing();return dressingFrames;}}
        public BitmapSource[] TransitionFrames {get{LoadDressing();return transitionFrames;}}
        public double GarmentWeight {
            get {
                switch(Id){
                    case "snow":case "rain":case "beat":return 1;
                    case "blossom":case "berry":case "classic":return -.65;
                    default:return 0;
                }
            }
        }
        public void LoadDressing(){
            if(dressingFrames==null)dressingFrames=ReadSheet("dress-"+Id+".png",4,1);
            if(transitionFrames==null)transitionFrames=ReadSheet("motion-"+Id+".png",BetweenFrames,4);
        }
        public void ReleaseDressing(){transitionFrames=null;dressingFrames=null;}
        static BitmapSource[] ReadSheet(string resource,int columns,int rows){
            var sheet=new BitmapImage();
            using(var stream=Asset(resource)){
                sheet.BeginInit();sheet.CacheOption=BitmapCacheOption.OnLoad;
                sheet.StreamSource=stream;sheet.EndInit();
            }
            sheet.Freeze();
            var result=new BitmapSource[columns*rows];
            for(int i=0;i<result.Length;i++){
                int col=i%columns,row=i/columns;
                int x=col*sheet.PixelWidth/columns,y=row*sheet.PixelHeight/rows;
                int right=(col+1)*sheet.PixelWidth/columns,bottom=(row+1)*sheet.PixelHeight/rows;
                result[i]=new CroppedBitmap(sheet,new Int32Rect(x,y,right-x,bottom-y));
                result[i].Freeze();
            }
            return result;
        }
    }
    Outfit[] outfits;
    bool WarmSkin {get{return outfits==null?prefs.skin=="claude":FindOutfit(prefs.skin).Warm;}}
    Outfit FindOutfit(string id){return Array.Find(outfits,entry=>entry.Id==id)??outfits[0];}
    readonly Dictionary<int,FabricFrame> rigCache=new Dictionary<int,FabricFrame>();
    double motionTime=-1,drawTime=-1,hx0=100,hy0,cx0,cy0,priorLiftX,priorLiftY;
    void LoadWardrobe(){
        outfits=new[]{
            new Outfit("classic","经典 · 海蓝",false,(BitmapSource[])sprites.Clone()),
            new Outfit("claude","Claude · 暖陶橙",true),
            new Outfit("blossom","海棠春衫",true),
            new Outfit("rain","小青蛙雨衣",false),
            new Outfit("astral","星夜观星师",false),
            new Outfit("berry","草莓甜点师",true),
            new Outfit("captain","珊瑚小船长",false),
            new Outfit("garden","向日葵园丁",true),
            new Outfit("snow","冬日雪绒",false),
            new Outfit("beat","霓虹鼓手",false)
        };
        SetSkin(prefs.skin,false);
    }
    void SetSkin(string skin,bool save){
        var outfit=FindOutfit(skin);
        if(save && prefs.skin==outfit.Id)return;
        bool animate=save && prefs.effects && IsVisible && visibleOutfit!=null;
        if(!animate || !RedirectDressing(outfit)){
            EndDressing(false);
            if(animate && visibleOutfit!=outfit)StartDressing(outfit);else DisplayOutfit(outfit);
        }
        prefs.skin=outfit.Id;
        ApplyBubbleTheme();
        RefreshNestVisual();
        if(wardrobe!=null)wardrobe.SelectOutfit(outfit.Id);
        if(save){Save();Animate();}
    }
    void ResetRig(){shown=-1;motionTime=drawTime=-1;strands.Reset();hems.Reset();hx0=100;rigCache.Clear();}
    void DrawRig(double t,int id){
        if(id<0||id>=PoseCount)id=4;
        bool stepping=stridePose.Active && id==4;
        if(!prefs.fabric && !stepping){if(shown!=id){pet.Source=FrameArt(id);shown=id;}return;}
        double dt=motionTime<0?0:Math.Min(.05,Math.Max(0,t-motionTime));motionTime=t;
        double vx=dt>.001?(lift.X-priorLiftX)/dt:0,vy=dt>.001?(lift.Y-priorLiftY)/dt:0;
        priorLiftX=lift.X;priorLiftY=lift.Y;
        if(drag){vx+=dragVx;vy+=dragVy;}else if(gliding){vx+=winVx;vy+=winVy;}
        else if(stepping){vx+=stridePose.Vx;vy+=stridePose.Vy;}
        double wind=prefs.idle?Math.Sin(t*1.9)*.9:0;
        double x=ClampVal(-vx*.022-(lean.Angle+dangle.Angle)*.19+wind,-15,15),y=ClampVal(-vy*.019,-9,9);
        strands.Step(dt,x,y);hems.Step(dt,x*.65,y*1.20+Math.Abs(x)*-.12);
        if(!stepping && shown==id && (t-drawTime<.032 || Math.Abs(strands.X-hx0)+Math.Abs(strands.Y-hy0)+Math.Abs(hems.X-cx0)+Math.Abs(hems.Y-cy0)<.24))return;
        FabricFrame frame;
        if(!rigCache.TryGetValue(id,out frame)){frame=new FabricFrame(FrameArt(id),id);rigCache[id]=frame;}
        if(stepping){
            frame.DrawWalking(visibleOutfit.Id,stridePose,prefs.size,prefs.fabric?strands:null,prefs.fabric?hems:null);
            pet.Source=frame.Image;
            // Force a normal frame after arrival or any interruption, even with fabric off.
            shown=-1;
        }else{
            frame.Draw(strands.X,strands.Y,hems.X,hems.Y);pet.Source=frame.Image;shown=id;
        }
        drawTime=t;hx0=strands.X;hy0=strands.Y;cx0=hems.X;cy0=hems.Y;
    }
    void WardrobeMenu(){
        Item("衣橱",OpenWardrobe);
        var clothes=new Forms.ToolStripMenuItem("换装");
        foreach(var outfit in outfits){
            var item=new Forms.ToolStripMenuItem(outfit.Title){Checked=prefs.skin==outfit.Id};
            item.Click+=delegate{SetSkin(outfit.Id,true);};
            clothes.DropDownItems.Add(item);
        }
        menu.Items.Add(clothes);
        Item("发梢与衣摆物理",()=>{prefs.fabric=!prefs.fabric;ResetRig();Animate();Save();},prefs.fabric);
    }
}
