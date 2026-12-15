using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Forms=System.Windows.Forms;

partial class Pet {
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hWnd,IntPtr hWndInsertAfter,int x,int y,int cx,int cy,uint uFlags);

    Window nestWin;
    Canvas nestCanvas;
    Border nestBadge;
    Ellipse nestGlow,nestSnapRing;
    Point nestDragDown;
    double nestPriorX,nestPriorY,nestLastMoveX;
    bool nestDragging,nestCarryPet;

    // Pet <-> Nest magnetic snapping state.
    bool dockedInNest,snappingToNest,magnetActive,snapCaughtInAir;
    string customSnapLine="";
    double glideStartedAt;

    static readonly string[] snapLines={
        "噗通！稳稳吸进小窝啦~",
        "咻地一下滑进贝壳抱枕里，好软乎！",
        "小窝磁场启动！大肥鱼安全归巢~",
        "贴贴小窝~ 这里就是最舒服的充电位！"
    };
    static readonly string[] catchSnapLines={
        "哇呀！被小窝一把稳稳接住啦~",
        "咻——精准入窝！满分降落！",
        "好厉害！小窝自动把我吸住缓冲了~"
    };
    static readonly string[] nestComeLines={
        "哇，小窝自己滑过来接我啦~",
        "噗通！顺势坐进移动小窝里咯~"
    };

    // Autonomous desktop life & locomotion state.
    bool walking;
    double walkTargetX,walkTargetY,walkSpeed;
    Action walkOnArrive;

    string lifeMode="";
    string lastLifeKind="";
    double lifeStarted,lifeUntil,nextLifeAt,lifePulseAt;
    bool lifeStageDone;
    string pendingTreasureId="",pendingTreasureName="";
    int lastGreetHour=-1;

    static readonly string[] treasureIds={"shell","starfish","fishjar","bottle","donut","pearl"};
    static readonly string[] treasureNames={"粉贝壳","金色海星","小鱼干罐","海浪漂流瓶","草莓甜甜圈","发光深海珍珠"};

    static readonly string[] strollLines={
        "出去溜达两步消消食，顺便巡逻一下桌面~",
        "今天桌面风平浪静，超适合摸鱼和晒太阳！",
        "哒哒哒~ 听说多散步尾巴会更有弹性哦！",
        "桌面巡逻完成，没有发现捣乱的小怪兽！"
    };
    static readonly string[] peekLines={
        "爸爸在忙什么呀？我悄悄凑近看一眼，不打扰你哦~",
        "辛苦啦爸爸！记得伸个懒腰、喝一口温水呀~",
        "哇，屏幕上的东西看起来好厉害！大肥鱼给你加油！",
        "嘿嘿，被我发现你在认真做事啦，奖励一颗小星星✦"
    };
    static readonly string[] chaseLines={
        "哇！抓到一只路过的亮晶晶小泡泡！",
        "跳起来接住！大肥鱼的反应速度是不是超快~",
        "噗滋~ 抓到一颗迷路的星光泡泡，收进口袋！"
    };
    static readonly string[] cozyLines={
        "回小窝躲一会儿，还是自己搭的窝最暖和啦~",
        "窝在贝壳抱枕里发发呆，幸福感爆棚！",
        "在小海灯下面看会儿故事书，沙沙沙~"
    };

    void SetupLife(){
        if(prefs.nestItems==null)prefs.nestItems=new List<string>();
        nextLifeAt=Now+8.5;
    }

    void StartLifeOnLaunch(){
        if(!prefs.life)return;
        if(prefs.nestLevel>0){
            EnsureNestShown(false);
        }
        nextLifeAt=Now+(prefs.nestLevel==0?6.5:18.0);
    }

    void CancelLife(){
        StopWalking();
        snappingToNest=false;
        SetNestMagnetHighlight(false);
        if(lifeMode!=""){
            lifeMode="";
            lifeUntil=0;
            lifeStageDone=false;
        }
        if(nextLifeAt<Now+16)nextLifeAt=Now+random.Next(22,38);
    }

    bool IsNestActive(){
        return prefs.life && prefs.nestLevel>0 && nestWin!=null && nestWin.IsVisible;
    }

    double DistToNest(){
        Point h=PetHomePosForNest();
        double dx=Left-h.X,dy=Top-h.Y;
        return Math.Sqrt(dx*dx+dy*dy);
    }

    void KeepNestBehindPet(){
        if(nestWin==null || !nestWin.IsVisible || !IsVisible)return;
        try{
            IntPtr petHwnd=new WindowInteropHelper(this).Handle;
            IntPtr nestHwnd=new WindowInteropHelper(nestWin).Handle;
            if(petHwnd!=IntPtr.Zero && nestHwnd!=IntPtr.Zero){
                // SWP_NOSIZE (0x1) | SWP_NOMOVE (0x2) | SWP_NOACTIVATE (0x10)
                SetWindowPos(nestHwnd,petHwnd,0,0,0,0,0x0013);
            }
        }catch{}
    }

    void SetNestMagnetHighlight(bool on){
        if(magnetActive==on)return;
        magnetActive=on;
        if(nestSnapRing!=null){
            nestSnapRing.BeginAnimation(OpacityProperty,new DoubleAnimation(on?0.95:0.0,TimeSpan.FromMilliseconds(on?140:180)));
        }
        if(nestCanvas!=null){
            var st=nestCanvas.RenderTransform as ScaleTransform;
            if(st==null){
                st=new ScaleTransform(1,1);
                nestCanvas.RenderTransformOrigin=new Point(0.5,0.75);
                nestCanvas.RenderTransform=st;
            }
            var dur=TimeSpan.FromMilliseconds(160);
            var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
            st.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(on?1.055:1.0,dur){EasingFunction=ease});
            st.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(on?1.055:1.0,dur){EasingFunction=ease});
        }
    }

    void ApplyDragNestMagnet(ref double targetLeft,ref double targetTop){
        if(!IsNestActive()){SetNestMagnetHighlight(false);return;}
        Point h=PetHomePosForNest();
        double dx=h.X-targetLeft,dy=h.Y-targetTop;
        double dist=Math.Sqrt(dx*dx+dy*dy);
        if(dist<135){
            SetNestMagnetHighlight(true);
            // Soft magnetic tug when close, without trapping the cursor.
            if(dist<92){
                double pull=0.30*(1.0-dist/92.0);
                targetLeft+=dx*pull;
                targetTop+=dy*pull;
            }
        }else{
            SetNestMagnetHighlight(false);
            dockedInNest=false;
        }
    }

    bool TrySnapToNestOnRelease(double vx,double vy){
        SetNestMagnetHighlight(false);
        if(!IsNestActive())return false;
        Point h=PetHomePosForNest();
        double dx=h.X-Left,dy=h.Y-Top;
        double dist=Math.Sqrt(dx*dx+dy*dy);
        if(dist>=135){dockedInNest=false;return false;}
        double speed=Math.Sqrt(vx*vx+vy*vy);
        // If user strongly flings her outward away from the nest, let her fly free!
        if(speed>460 && (vx*dx+vy*dy)<0){dockedInNest=false;return false;}
        BeginSnapIntoNest(speed>240,"");
        return true;
    }

    bool CheckGlideNestCapture(double dt){
        if(!IsNestActive() || Now-glideStartedAt<0.16)return false;
        Point h=PetHomePosForNest();
        double dx=h.X-Left,dy=h.Y-Top;
        double dist=Math.Sqrt(dx*dx+dy*dy);
        if(dist>138)return false;
        double speed=Math.Sqrt(winVx*winVx+winVy*winVy);
        if(dist>1){
            double accel=1650*(1.0-dist/145.0)+420;
            winVx+=dx/dist*accel*dt;
            winVy+=dy/dist*accel*dt;
        }
        SetNestMagnetHighlight(true);
        if(dist<76 || (dist<114 && speed<620)){
            gliding=false;winVx=0;winVy=0;
            SetNestMagnetHighlight(false);
            BeginSnapIntoNest(true,"");
            return true;
        }
        return false;
    }

    void BeginSnapIntoNest(bool caughtInAir,string customLine){
        CancelLife();
        gliding=false;winVx=0;winVy=0;
        snappingToNest=true;
        snapCaughtInAir=caughtInAir;
        customSnapLine=customLine??"";
        KeepNestBehindPet();
    }

    void FinishSnapIntoNest(){
        snappingToNest=false;
        dockedInNest=true;
        Point h=PetHomePosForNest();
        Left=h.X;Top=h.Y;
        Clamp();Save();
        KeepNestBehindPet();
        AnimateNestPop();
        ClickTone(chime);
        squashVel-=4.5;
        hopVy=26;
        dangleVel*=0.3;
        Burst(Width*0.5,Height-prefs.size*0.52,"♥",6);
        Burst(Width*0.5,Height-prefs.size*0.62,"✦",6);
        if(!sleep && !busy && !editor.IsVisible){
            Pose(snapCaughtInAir?15:2,2.4);
            string line=!String.IsNullOrEmpty(customSnapLine)
                ?customSnapLine
                :(snapCaughtInAir?Pick("catchSnap",catchSnapLines):Pick("snap",snapLines));
            Say(line,3.0);
        }
        customSnapLine="";
    }

    void ReseatIfDocked(){
        if(dockedInNest && IsNestActive()){
            Point h=PetHomePosForNest();
            Left=h.X;Top=h.Y;
            Clamp();
            KeepNestBehindPet();
        }
    }

    void SetDesktopLife(bool enable){
        prefs.life=enable;
        if(!enable){
            CancelLife();
            HideNest();
        }else{
            if(prefs.nestLevel>0 && IsVisible)EnsureNestShown(false);
            nextLifeAt=Now+8;
        }
        Save();
    }

    // --- Cozy Desktop Nest Window & Vector Art ---
    Point DefaultNestPos(){
        Rect a=SystemParameters.WorkArea;
        double nx=a.Right-244;
        double ny=a.Bottom-156;
        return new Point(Math.Max(a.Left+8,nx),Math.Max(a.Top+8,ny));
    }

    Point GetNestPos(){
        Rect a=SystemParameters.WorkArea;
        if(prefs.nestX<0 || prefs.nestY<0){
            Point d=DefaultNestPos();
            prefs.nestX=d.X;prefs.nestY=d.Y;
        }
        prefs.nestX=Math.Max(a.Left+4,Math.Min(a.Right-224,prefs.nestX));
        prefs.nestY=Math.Max(a.Top+4,Math.Min(a.Bottom-156,prefs.nestY));
        return new Point(prefs.nestX,prefs.nestY);
    }

    Point PetHomePosForNest(){
        Point n=GetNestPos();
        // Align pet's feet snugly onto the cozy rug center inside the nest.
        double px=n.X+110-Width*0.5;
        double py=n.Y+124-Height;
        Rect a=SystemParameters.WorkArea;
        px=Math.Max(a.Left,Math.Min(a.Right-Width,px));
        py=Math.Max(a.Top,Math.Min(a.Bottom-Height,py));
        return new Point(px,py);
    }

    void EnsureNestShown(bool pop){
        if(!IsVisible || !prefs.life || prefs.nestLevel<=0)return;
        if(nestWin==null){
            CreateNestWindow();
        }
        Point pos=GetNestPos();
        nestWin.Left=pos.X;
        nestWin.Top=pos.Y;
        nestWin.Topmost=prefs.pinned;
        RefreshNestVisual();
        if(!nestWin.IsVisible)nestWin.Show();
        // Keep the pet smoothly above her nest without flashing or stealing focus.
        KeepNestBehindPet();
        if(pop)AnimateNestPop();
    }

    void HideNest(){
        SetNestMagnetHighlight(false);
        dockedInNest=false;snappingToNest=false;
        if(nestWin!=null && nestWin.IsVisible)nestWin.Hide();
    }

    void CloseNest(){
        if(nestWin==null)return;
        var w=nestWin;
        nestWin=null;nestCanvas=null;nestBadge=null;nestGlow=null;nestSnapRing=null;
        dockedInNest=false;snappingToNest=false;magnetActive=false;
        try{w.Close();}catch{}
    }

    void SyncNestTopmost(){
        if(nestWin!=null){
            nestWin.Topmost=prefs.pinned;
            KeepNestBehindPet();
        }
    }

    void CreateNestWindow(){
        nestCanvas=new Canvas{Width=220,Height=154,Background=Brushes.Transparent,Cursor=Cursors.Hand};
        nestWin=new Window{
            Title="大肥鱼的小窝",
            WindowStyle=WindowStyle.None,
            AllowsTransparency=true,
            Background=Brushes.Transparent,
            ResizeMode=ResizeMode.NoResize,
            ShowInTaskbar=false,
            ShowActivated=false,
            Topmost=prefs.pinned,
            Width=220,
            Height=154,
            FontFamily=uiFont,
            UseLayoutRounding=true,
            Content=nestCanvas
        };
        TextOptions.SetTextFormattingMode(nestWin,TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(nestWin,TextRenderingMode.ClearType);

        nestCanvas.MouseEnter+=delegate{
            if(nestBadge!=null)nestBadge.BeginAnimation(OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(160)));
        };
        nestCanvas.MouseLeave+=delegate{
            if(nestBadge!=null)nestBadge.BeginAnimation(OpacityProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(220)));
        };
        nestCanvas.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){
            nestDragDown=nestWin.PointToScreen(e.GetPosition(nestWin));
            nestPriorX=nestWin.Left;nestPriorY=nestWin.Top;
            nestLastMoveX=nestWin.Left;
            nestDragging=false;
            nestCarryPet=dockedInNest || (!drag && !gliding && !walking && DistToNest()<48);
            if(nestCarryPet){
                dockedInNest=true;
                CancelLife();
            }
            nestCanvas.CaptureMouse();
        };
        nestCanvas.MouseMove+=delegate(object s,MouseEventArgs e){
            if(!nestCanvas.IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed)return;
            Point cur=nestWin.PointToScreen(e.GetPosition(nestWin));
            Vector d=cur-nestDragDown;
            if(d.Length>5)nestDragging=true;
            if(!nestDragging)return;
            var src=PresentationSource.FromVisual(nestWin);
            if(src!=null && src.CompositionTarget!=null)d=src.CompositionTarget.TransformFromDevice.Transform(d);
            Rect a=SystemParameters.WorkArea;
            double newX=Math.Max(a.Left+4,Math.Min(a.Right-224,nestPriorX+d.X));
            double newY=Math.Max(a.Top+4,Math.Min(a.Bottom-156,nestPriorY+d.Y));
            double stepX=newX-nestLastMoveX;
            nestLastMoveX=newX;
            nestWin.Left=newX;
            nestWin.Top=newY;
            prefs.nestX=newX;
            prefs.nestY=newY;
            if(nestCarryPet){
                Point h=PetHomePosForNest();
                Left=h.X;Top=h.Y;
                tiltVel+=ClampVal(-stepX*8.5,-160,160);
                KeepNestBehindPet();
            }else{
                SetNestMagnetHighlight(DistToNest()<135);
            }
        };
        nestCanvas.MouseLeftButtonUp+=delegate{
            if(!nestCanvas.IsMouseCaptured)return;
            nestCanvas.ReleaseMouseCapture();
            SetNestMagnetHighlight(false);
            if(nestDragging){
                prefs.nestX=nestWin.Left;
                prefs.nestY=nestWin.Top;
                Save();
                if(nestCarryPet){
                    KeepNestBehindPet();
                    AnimateNestPop();
                    squashVel-=2.2;
                }else if(DistToNest()<135 && !drag && !gliding && !playing){
                    BeginSnapIntoNest(false,Pick("nestCome",nestComeLines));
                }else{
                    AnimateNestPop();
                }
            }else{
                CallPetHome();
            }
            nestDragging=false;
            nestCarryPet=false;
        };
        nestCanvas.MouseRightButtonUp+=delegate{ShowPetMenu();};
    }

    void AnimateNestPop(){
        if(nestCanvas==null)return;
        var st=new ScaleTransform(1,1);
        nestCanvas.RenderTransformOrigin=new Point(0.5,0.85);
        nestCanvas.RenderTransform=st;
        var dur=TimeSpan.FromMilliseconds(260);
        var back=new BackEase{Amplitude=0.5,EasingMode=EasingMode.EaseOut};
        st.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(0.84,1.0,dur){EasingFunction=back});
        st.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(0.84,1.0,dur){EasingFunction=back});
    }

    void RefreshNestVisual(){
        if(nestCanvas==null || prefs.nestLevel<=0)return;
        nestCanvas.Children.Clear();
        nestGlow=null;

        bool warm=WarmSkin;
        string cOutline=warm?"#945B44":"#3D6BB3";
        string cRug1=warm?"#FFF6EC":"#EFF7FF";
        string cRug2=warm?"#F6DFC9":"#CFE6FF";
        string cTrim=warm?"#E3976C":"#6AAAF8";
        string cCushion1=warm?"#FFE7D1":"#DDF0FF";
        string cCushion2=warm?"#F0AE84":"#84BEFF";
        string cLampGlow=warm?"#FFE08A":"#9EEEFF";
        string cAccent=warm?"#DC794C":"#4B92FF";

        nestCanvas.Effect=new DropShadowEffect{
            Color=warm?Color.FromRgb(108,54,32):Color.FromRgb(38,88,175),
            BlurRadius=14,ShadowDepth=4,Direction=270,Opacity=0.24
        };

        int lv=prefs.nestLevel;
        int itemCount=prefs.nestItems==null?0:prefs.nestItems.Count;
        nestCanvas.ToolTip="大肥鱼的小窝  ·  Lv."+lv+"（宝贝 "+itemCount+"/6）\n左键点小窝唤她回家  ·  拖动可挪动小窝位置";

        // Lv.4: Arching star bunting garland overhead (behind lamp/cushion)
        if(lv>=4){
            var cord=new System.Windows.Shapes.Path{
                Stroke=Brush(cTrim),StrokeThickness=1.5,Opacity=0.88,
                Data=Geometry.Parse("M 26,44 Q 110,16 194,44")
            };
            nestCanvas.Children.Add(cord);
            double[] sx={44,76,110,144,176};
            double[] sy={35,28,25,28,35};
            for(int i=0;i<sx.Length;i++){
                var star=new TextBlock{
                    Text=i%2==0?"✦":"★",
                    FontFamily=uiFont,FontSize=i==2?14:11,
                    Foreground=Brush(i%2==0?"#FFCC55":cAccent)
                };
                Canvas.SetLeft(star,sx[i]-6);Canvas.SetTop(star,sy[i]-6);
                nestCanvas.Children.Add(star);
            }
        }

        // Lv.1: Cozy Scalloped Woven Rug Base
        // Magnetic attraction glow ring (lights up when pet or nest gets within snap range)
        nestSnapRing=new Ellipse{
            Width=206,Height=68,
            Stroke=Brush(cAccent),StrokeThickness=2.4,
            StrokeDashArray=new DoubleCollection(new[]{6.0,4.0}),
            Fill=new RadialGradientBrush(Color.FromArgb(65,255,255,255),Color.FromArgb(0,255,255,255)),
            Opacity=magnetActive?0.95:0.0,
            IsHitTestVisible=false
        };
        Canvas.SetLeft(nestSnapRing,7);Canvas.SetTop(nestSnapRing,77);
        nestCanvas.Children.Add(nestSnapRing);

        var rugOuter=new Ellipse{
            Width=192,Height=58,
            Fill=new LinearGradientBrush(Brush(cRug1).Color,Brush(cRug2).Color,90),
            Stroke=Brush(cOutline),StrokeThickness=1.8
        };
        Canvas.SetLeft(rugOuter,14);Canvas.SetTop(rugOuter,82);
        nestCanvas.Children.Add(rugOuter);

        var rugInner=new Ellipse{
            Width=164,Height=42,
            Fill=Brush(warm?"#FFFDF9":"#F8FCFF"),
            Stroke=Brush(cTrim),StrokeThickness=1.3,
            StrokeDashArray=new DoubleCollection(new[]{4.0,3.0})
        };
        Canvas.SetLeft(rugInner,28);Canvas.SetTop(rugInner,90);
        nestCanvas.Children.Add(rugInner);

        // Lv.2: Scalloped Fluffy Seashell Backrest Cushion & Cute Whale Plushie Pillow
        if(lv>=2){
            var shell=new System.Windows.Shapes.Path{
                Fill=new LinearGradientBrush(Brush(cCushion1).Color,Brush(cCushion2).Color,90),
                Stroke=Brush(cOutline),StrokeThickness=1.7,
                Data=Geometry.Parse("M 48,100 C 44,74 56,56 76,58 C 86,44 134,44 144,58 C 164,56 176,74 172,100 C 152,110 68,110 48,100 Z")
            };
            nestCanvas.Children.Add(shell);

            // Delicate shell rib lines
            string[] ribs={
                "M 76,104 Q 72,78 76,58",
                "M 110,106 L 110,48",
                "M 144,104 Q 148,78 144,58"
            };
            foreach(string r in ribs){
                nestCanvas.Children.Add(new System.Windows.Shapes.Path{
                    Stroke=Brush(cOutline),StrokeThickness=1.1,Opacity=0.30,Data=Geometry.Parse(r)
                });
            }

            // Cute mini whale plushie pillow on left side
            var whaleBody=new Ellipse{
                Width=34,Height=24,
                Fill=new LinearGradientBrush(Color.FromRgb(138,200,255),Color.FromRgb(84,148,242),90),
                Stroke=Brush("#32589C"),StrokeThickness=1.4
            };
            Canvas.SetLeft(whaleBody,30);Canvas.SetTop(whaleBody,84);
            nestCanvas.Children.Add(whaleBody);
            var whaleTail=new System.Windows.Shapes.Path{
                Fill=Brush("#72B4FA"),Stroke=Brush("#32589C"),StrokeThickness=1.3,
                Data=Geometry.Parse("M 31,96 Q 21,92 20,84 Q 26,89 31,92 Q 24,99 20,104 Q 26,101 31,96 Z")
            };
            nestCanvas.Children.Add(whaleTail);
            var whaleEye=new System.Windows.Shapes.Path{
                Stroke=Brush("#243E73"),StrokeThickness=1.4,
                Data=Geometry.Parse("M 48,94 Q 51,91 54,94")
            };
            nestCanvas.Children.Add(whaleEye);
            var whaleBlush=new Ellipse{Width=5,Height=3,Fill=Brush("#FF9EB8"),Opacity=0.8};
            Canvas.SetLeft(whaleBlush,52);Canvas.SetTop(whaleBlush,97);
            nestCanvas.Children.Add(whaleBlush);
        }

        // Lv.3: Coral/Moon Lamp Post & Glowing Lantern hanging clearly over the right edge
        if(lv>=3){
            var post=new System.Windows.Shapes.Path{
                Stroke=Brush(cOutline),StrokeThickness=3.0,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
                Data=Geometry.Parse("M 188,108 C 198,74 195,38 176,30 C 166,26 160,33 160,42")
            };
            nestCanvas.Children.Add(post);

            bool night=DateTime.Now.Hour>=18 || DateTime.Now.Hour<6;
            var glowBrush=new RadialGradientBrush();
            glowBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(night?225:175),255,236,158),0.0));
            glowBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(night?120:78),255,220,130),0.48));
            glowBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0,255,220,130),1.0));
            nestGlow=new Ellipse{Width=58,Height=58,Fill=glowBrush,IsHitTestVisible=false};
            Canvas.SetLeft(nestGlow,131);Canvas.SetTop(nestGlow,24);
            nestCanvas.Children.Add(nestGlow);

            var lantern=new Border{
                Width=18,Height=21,
                CornerRadius=new CornerRadius(9,9,7,7),
                Background=new LinearGradientBrush(Color.FromRgb(255,253,230),Brush(cLampGlow).Color,90),
                BorderBrush=Brush(cOutline),BorderThickness=new Thickness(1.4)
            };
            Canvas.SetLeft(lantern,151);Canvas.SetTop(lantern,42);
            nestCanvas.Children.Add(lantern);

            var pulseAnim=new DoubleAnimation(night?0.72:0.52,1.0,TimeSpan.FromSeconds(2.2)){
                AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,
                EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}
            };
            nestGlow.BeginAnimation(OpacityProperty,pulseAnim);
        }

        // Lv.4: Mini Storybook Stack & Teacup on front-right edge
        if(lv>=4){
            var book1=new Border{
                Width=26,Height=9,CornerRadius=new CornerRadius(2.5),
                Background=Brush(warm?"#E89D72":"#6CB4FF"),
                BorderBrush=Brush(cOutline),BorderThickness=new Thickness(1.2)
            };
            Canvas.SetLeft(book1,152);Canvas.SetTop(book1,108);
            nestCanvas.Children.Add(book1);
            var book2=new Border{
                Width=22,Height=8,CornerRadius=new CornerRadius(2.5),
                Background=Brush("#FFF7E8"),
                BorderBrush=Brush(cOutline),BorderThickness=new Thickness(1.2)
            };
            Canvas.SetLeft(book2,154);Canvas.SetTop(book2,101);
            nestCanvas.Children.Add(book2);
        }

        // Render Collected Treasures inside the nest!
        if(prefs.nestItems!=null){
            foreach(string id in prefs.nestItems){
                DrawNestTreasure(id,cOutline);
            }
        }

        // Hover nameplate pill at bottom
        nestBadge=new Border{
            CornerRadius=new CornerRadius(10),
            Background=Brush(warm?"#EEFFF9F3":"#EEF4FAFF"),
            BorderBrush=Brush(cTrim),
            BorderThickness=new Thickness(1.2),
            Padding=new Thickness(9,2.5,9,3),
            Opacity=0,
            IsHitTestVisible=false,
            Child=new TextBlock{
                Text="大肥鱼的小窝  ·  Lv."+lv,
                FontFamily=uiFont,FontSize=11,FontWeight=FontWeights.SemiBold,
                Foreground=Brush(warm?"#66392A":"#224482")
            }
        };
        nestBadge.Measure(new Size(220,40));
        Canvas.SetLeft(nestBadge,(220-nestBadge.DesiredSize.Width)*0.5);
        Canvas.SetTop(nestBadge,126);
        nestCanvas.Children.Add(nestBadge);
    }

    void DrawNestTreasure(string id,string outlineHex){
        switch(id){
            case "shell":
                var sh=new System.Windows.Shapes.Path{
                    Fill=Brush("#FFD4E5"),Stroke=Brush("#B35E7E"),StrokeThickness=1.2,
                    Data=Geometry.Parse("M 56,120 Q 52,110 62,107 Q 72,110 68,120 Z")
                };
                nestCanvas.Children.Add(sh);
                break;
            case "starfish":
                var sf=new TextBlock{Text="★",FontFamily=uiFont,FontSize=16,Foreground=Brush("#FFB647")};
                Canvas.SetLeft(sf,74);Canvas.SetTop(sf,108);
                nestCanvas.Children.Add(sf);
                break;
            case "donut":
                var dn=new Ellipse{
                    Width=17,Height=14,Fill=Brush("#FF9BC0"),
                    Stroke=Brush("#B8587A"),StrokeThickness=1.3
                };
                Canvas.SetLeft(dn,98);Canvas.SetTop(dn,112);
                nestCanvas.Children.Add(dn);
                var hole=new Ellipse{Width=5,Height=4,Fill=Brush("#FFF8F0")};
                Canvas.SetLeft(hole,104);Canvas.SetTop(hole,117);
                nestCanvas.Children.Add(hole);
                break;
            case "bottle":
                var bt=new Border{
                    Width=10,Height=15,CornerRadius=new CornerRadius(4),
                    Background=Brush("#B8F0FF"),BorderBrush=Brush("#4388B8"),BorderThickness=new Thickness(1.2)
                };
                Canvas.SetLeft(bt,124);Canvas.SetTop(bt,109);
                nestCanvas.Children.Add(bt);
                var cork=new Border{Width=6,Height=4,CornerRadius=new CornerRadius(1),Background=Brush("#C98E5B")};
                Canvas.SetLeft(cork,126);Canvas.SetTop(cork,106);
                nestCanvas.Children.Add(cork);
                break;
            case "fishjar":
                var jar=new Border{
                    Width=15,Height=16,CornerRadius=new CornerRadius(4),
                    Background=Brush("#FFE8B8"),BorderBrush=Brush("#B87A3E"),BorderThickness=new Thickness(1.2),
                    Child=new TextBlock{Text="✦",FontSize=8,Foreground=Brush("#D97A2B"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}
                };
                Canvas.SetLeft(jar,138);Canvas.SetTop(jar,108);
                nestCanvas.Children.Add(jar);
                break;
            case "pearl":
                var pr=new Ellipse{
                    Width=12,Height=12,
                    Fill=new RadialGradientBrush(Colors.White,Color.FromRgb(186,232,255)),
                    Stroke=Brush(outlineHex),StrokeThickness=1.1
                };
                Canvas.SetLeft(pr,172);Canvas.SetTop(pr,116);
                nestCanvas.Children.Add(pr);
                break;
        }
    }

    // --- Autonomous Locomotion ---
    void StartWalk(double targetX,double targetY,double speed,Action onArrive){
        Rect a=SystemParameters.WorkArea;
        walkTargetX=Math.Max(a.Left,Math.Min(a.Right-Width,targetX));
        walkTargetY=Math.Max(a.Top,Math.Min(a.Bottom-Height,targetY));
        walkSpeed=speed;
        route=new WalkPath(new Point(Left,Top),new Point(walkTargetX,walkTargetY),speed,prefs.size);
        lastFootfall=0;
        walkOnArrive=onArrive;
        walking=true;
        dockedInNest=false;
        snappingToNest=false;
        activity="";
    }

    // --- Public / Menu Triggerable Life Actions ---
    void CallPetHome(){
        if(busy||playing||editor.IsVisible)return;
        CancelMic();
        sleep=false;
        CancelLife();
        if(prefs.nestLevel<=0){
            TriggerBuildNestEvent();
            return;
        }
        Point homePt=PetHomePosForNest();
        lifeMode="cozy";
        lifeStarted=Now;lifeUntil=Now+12;lifeStageDone=false;
        Say("收到！回我的小窝去咯~",2.8);
        StartWalk(homePt.X,homePt.Y,148,delegate{
            lifeMode="";
            dockedInNest=true;
            EnsureNestShown(true);
            hopVy=-130;squashVel+=2.4;
            Burst(Width*0.5,Height-prefs.size*0.6,"♥",7);
            Pose(2,2.4);
            Say(Pick("cozy",cozyLines),3.4);
        });
    }

    void TriggerNestAction(){
        if(busy||playing||editor.IsVisible)return;
        if(!prefs.life)SetDesktopLife(true);
        if(prefs.nestLevel<4){
            TriggerBuildNestEvent();
        }else{
            CallPetHome();
        }
    }

    void TriggerRandomLifeEvent(bool manual){
        if(busy||playing||editor.IsVisible||drag||gliding)return;
        if(manual){
            CancelMic();
            sleep=false;
            if(!prefs.life)SetDesktopLife(true);
            CancelLife();
        }

        // Priority: build/upgrade nest until Lv.4 (high chance automatically, or in rotation)
        if(prefs.nestLevel==0 || (prefs.nestLevel<4 && (manual?random.Next(3)==0:random.Next(100)<42))){
            TriggerBuildNestEvent();
            return;
        }

        // Build candidate pool avoiding immediate repeat
        var pool=new List<string>{"treasure","stroll","peek","chase","time"};
        if(prefs.nestLevel>=1)pool.Add("cozy");
        if(prefs.nestLevel<4)pool.Add("build");
        pool.Remove(lastLifeKind);
        string pick=pool[random.Next(pool.Count)];
        lastLifeKind=pick;

        switch(pick){
            case "build": TriggerBuildNestEvent(); break;
            case "treasure": TriggerTreasureEvent(); break;
            case "cozy": TriggerCozyHomeEvent(); break;
            case "peek": TriggerPeekCursorEvent(); break;
            case "chase": TriggerChaseBubbleEvent(); break;
            case "time": TriggerTimeMoodEvent(); break;
            default: TriggerStrollEvent(); break;
        }
    }

    void TriggerBuildNestEvent(){
        lastLifeKind="build";
        if(prefs.nestLevel>=4){
            TriggerCozyHomeEvent();
            return;
        }
        int nextLv=prefs.nestLevel+1;
        Point homePt=PetHomePosForNest();
        lifeMode="build";
        lifeStarted=Now;lifeUntil=Now+18;lifeStageDone=false;
        string announce=nextLv==1
            ?"哇！我打算在桌面角落搭一个属于自己的小窝~"
            :(nextLv==2?"小窝有点空，我去搬软乎乎的贝壳抱枕来~"
            :(nextLv==3?"我要给小窝挂一盏会发光的小海灯咯~"
            :"最后一步！给小窝挂上星光彩旗，升级成秘密基地！"));
        Say(announce,3.6);
        StartWalk(homePt.X,homePt.Y,140,delegate{
            lifeStarted=Now;
            lifeUntil=Now+3.4;
            lifePulseAt=Now;
            Say(nextLv==1?"铺好海浪圆毯，拍拍平…":"叮叮当当，认真布置小窝中…",3.4);
        });
    }

    void FinishBuildNestStage(){
        lifeStageDone=true;
        prefs.nestLevel=Math.Min(4,prefs.nestLevel+1);
        dockedInNest=true;
        Save();
        EnsureNestShown(true);
        ClickTone(chime);
        hopVy=-210;squashVel+=3.4;
        Burst(Width*0.5,Height-prefs.size*0.62,"✦",9);
        Burst(Width*0.5,Height-prefs.size*0.72,"♥",6);
        string done=prefs.nestLevel==1
            ?"叮咚！小窝铺好海浪地毯啦（Lv.1）~ 拖小窝可以挪位置哦！"
            :(prefs.nestLevel==2?"软乎乎的贝壳靠垫和小鲸鱼抱枕摆好啦（Lv.2）！"
            :(prefs.nestLevel==3?"亮晶晶的珊瑚小夜灯点亮咯（Lv.3）~ 晚上也能陪爸爸！"
            :"大功告成！大肥鱼的桌面秘密基地满级啦（Lv.4）！"));
        Pose(7,3.0);
        Say(done,4.5);
        lifeMode="";
        nextLifeAt=Now+random.Next(28,46);
    }

    void TriggerTreasureEvent(){
        lastLifeKind="treasure";
        if(prefs.nestItems==null)prefs.nestItems=new List<string>();
        // Prefer an uncollected treasure if any left.
        var missing=new List<int>();
        for(int i=0;i<treasureIds.Length;i++){
            if(!prefs.nestItems.Contains(treasureIds[i]))missing.Add(i);
        }
        int idx=missing.Count>0?missing[random.Next(missing.Count)]:random.Next(treasureIds.Length);
        pendingTreasureId=treasureIds[idx];
        pendingTreasureName=treasureNames[idx];

        Rect a=SystemParameters.WorkArea;
        double tx=a.Left+40+random.NextDouble()*Math.Max(60,a.Width-Width-80);
        double ty=a.Bottom-Height-random.Next(6,86);
        lifeMode="treasure";
        lifeStarted=Now;lifeUntil=Now+22;lifeStageDone=false;
        Say("咦？桌面那边好像有什么亮晶晶的小宝贝！我去看看~",3.2);
        StartWalk(tx,ty,146,delegate{
            ClickTone(chime);
            hopVy=-180;squashVel+=2.8;
            Pose(15,2.2);
            Burst(Width*0.5,Height-prefs.size*0.58,"✦",9);
            bool brandNew=!prefs.nestItems.Contains(pendingTreasureId);
            if(prefs.nestLevel>0){
                Say(brandNew
                    ?("哇！捡到【"+pendingTreasureName+"】！快搬回小窝摆好~")
                    :("又发现一颗【"+pendingTreasureName+"】！擦亮带回小窝~"),3.4);
                lifeStarted=Now;
                lifeUntil=Now+1.7;
                lifeStageDone=true;
            }else{
                Say("哇！在桌面捡到【"+pendingTreasureName+"】！等搭好小窝就摆进去~",3.8);
                if(brandNew){prefs.nestItems.Add(pendingTreasureId);Save();}
                lifeMode="";
                nextLifeAt=Now+random.Next(26,44);
            }
        });
    }

    void TriggerCozyHomeEvent(){
        lastLifeKind="cozy";
        Point homePt=PetHomePosForNest();
        lifeMode="cozy";
        lifeStarted=Now;lifeUntil=Now+18;lifeStageDone=false;
        Say("有点想回小窝躺会儿啦~",2.6);
        StartWalk(homePt.X,homePt.Y,132,delegate{
            lifeMode="";
            dockedInNest=true;
            EnsureNestShown(false);
            string[] acts={"read","snack","nap"};
            string act=acts[random.Next(acts.Length)];
            BeginMove(act,true);
            Say(act=="read"?"在小窝里翻会儿绘本，沙沙沙~"
                :(act=="snack"?"窝在抱枕旁边偷偷啃个甜甜圈~":"小窝太舒服啦，眯一会儿~"),3.6);
            nextLifeAt=Now+random.Next(30,52);
        });
    }

    void TriggerStrollEvent(){
        lastLifeKind="stroll";
        Rect a=SystemParameters.WorkArea;
        // Cruise gently along the lower band of the desktop so we don't cover center work area.
        double tx=a.Left+28+random.NextDouble()*Math.Max(60,a.Width-Width-56);
        double ty=a.Bottom-Height-random.Next(4,54);
        lifeMode="stroll";
        lifeStarted=Now;lifeUntil=Now+16;lifeStageDone=false;
        Say("出去溜达溜达，顺便活动一下鲸鱼尾巴~",2.8);
        StartWalk(tx,ty,122,delegate{
            lifeMode="";
            Pose(random.Next(2)==0?1:15,2.5);
            Burst(Width*0.5,Height-prefs.size*0.65,"♪",5);
            Say(Pick("stroll",strollLines),3.5);
            nextLifeAt=Now+random.Next(28,48);
        });
    }

    void TriggerPeekCursorEvent(){
        lastLifeKind="peek";
        var c=Forms.Cursor.Position;
        Point cur=new Point(c.X,c.Y);
        var src=PresentationSource.FromVisual(this);
        if(src!=null && src.CompositionTarget!=null){
            cur=src.CompositionTarget.TransformFromDevice.Transform(cur);
        }
        Rect a=SystemParameters.WorkArea;
        // Politely stop ~170px beside the cursor so we NEVER block clicking!
        double side=(cur.X>a.Left+a.Width*0.5)?-1:1;
        double tx=cur.X+side*175-Width*0.5;
        double ty=cur.Y-Height+prefs.size*0.55;
        tx=Math.Max(a.Left+12,Math.Min(a.Right-Width-12,tx));
        ty=Math.Max(a.Top+12,Math.Min(a.Bottom-Height-8,ty));

        lifeMode="peek";
        lifeStarted=Now;lifeUntil=Now+15;lifeStageDone=false;
        StartWalk(tx,ty,142,delegate{
            lifeMode="";
            Pose(15,3.2);
            tiltVel+=(side<0?120:-120);
            Burst(Width*0.5,Height-prefs.size*0.7,"✦",5);
            Say(Pick("peek",peekLines),4.0);
            nextLifeAt=Now+random.Next(32,54);
        });
    }

    void TriggerChaseBubbleEvent(){
        lastLifeKind="chase";
        lifeMode="chase";
        lifeStarted=Now;lifeUntil=Now+3.2;lifeStageDone=false;lifePulseAt=Now;
        Say("呀！飘来一颗亮晶晶的星光泡泡！看我抓住它~",3.0);
        Burst(Width*0.5+random.Next(-35,36),Height-prefs.size*0.85,"○",4);
    }

    void TriggerTimeMoodEvent(){
        lastLifeKind="time";
        int h=DateTime.Now.Hour;
        lastGreetHour=h;
        string msg;
        int pose=1;
        if(h>=6 && h<=10){msg="早安爸爸！小窝通风完毕，今天也要元气满满哦~";pose=7;}
        else if(h>=11 && h<=13){msg="中午啦！大肥鱼肚子咕噜噜响了，爸爸记得按时吃饭呀~";pose=14;}
        else if(h>=14 && h<=17){msg="下午茶时间到~ 我在小窝里藏了甜甜圈分你一半！";pose=14;}
        else if(h>=18 && h<=22){
            msg=prefs.nestLevel>=3?"天黑啦，我把小窝的珊瑚小夜灯调亮咯，陪你一起~":"晚上好爸爸！忙完记得早点休息呀~";
            pose=2;
            if(prefs.nestLevel>=3)RefreshNestVisual();
        }else{
            msg="已经夜深啦，爸爸别熬太晚哦，大肥鱼在小窝里守着你~";pose=6;
        }
        Pose(pose,3.2);
        hopVy=-110;
        Burst(Width*0.5,Height-prefs.size*0.68,"♥",6);
        Say(msg,4.4);
        nextLifeAt=Now+random.Next(34,58);
    }

    // --- Per-Frame Life Step called from Frame(t) ---
    bool StepLife(double dt,double t,bool canStartNew,ref int spriteId,ref double animLiftX,ref double animLiftY,ref double animLean,ref double animSquash){
        if(walking)return StepWalk(dt,ref spriteId,ref animLiftX,ref animLiftY,ref animLean,ref animSquash);
        if(!prefs.life)return false;

        // 0) Smooth magnetic snap slide into nest
        if(snappingToNest){
            Point h=PetHomePosForNest();
            double dx=h.X-Left,dy=h.Y-Top;
            double dist=Math.Sqrt(dx*dx+dy*dy);
            if(dist<=3.0){
                FinishSnapIntoNest();
                return false;
            }
            double k=1.0-Math.Exp(-18.0*dt);
            Left+=dx*k;
            Top+=dy*k;
            animLean=ClampVal(dx*0.18,-14,14);
            animLiftY=-Math.Min(16,dist*0.14);
            spriteId=10;
            KeepNestBehindPet();
            return true;
        }

        // 2) Active in-place life event phase
        if(lifeMode=="build"){
            double age=t-lifeStarted;
            animLiftY=-Math.Abs(Math.Sin(age*7.5))*11.0;
            animLean=5.5*Math.Sin(age*9.0);
            spriteId=((int)(age*3.5)%2==0)?7:9;
            if(t>=lifePulseAt){
                lifePulseAt=t+0.42;
                Burst(Width*0.5+random.Next(-32,33),Height-prefs.size*0.55,"✦",3);
            }
            if(t>=lifeUntil && !lifeStageDone){
                FinishBuildNestStage();
            }
            return true;
        }

        if(lifeMode=="treasure" && lifeStageDone){
            // Brief excited pause after finding treasure, then carry it home to nest!
            spriteId=15;
            animLiftY=-Math.Abs(Math.Sin((t-lifeStarted)*6.0))*7.0;
            if(t>=lifeUntil){
                lifeStageDone=false;
                Point homePt=PetHomePosForNest();
                StartWalk(homePt.X,homePt.Y,145,delegate{
                    if(prefs.nestItems==null)prefs.nestItems=new List<string>();
                    bool isNew=!prefs.nestItems.Contains(pendingTreasureId);
                    if(isNew)prefs.nestItems.Add(pendingTreasureId);
                    dockedInNest=true;
                    Save();
                    EnsureNestShown(true);
                    ClickTone(pop);
                    hopVy=-170;squashVel+=3.0;
                    Pose(7,2.8);
                    Burst(Width*0.5,Height-prefs.size*0.62,"♥",6);
                    Burst(Width*0.5,Height-prefs.size*0.70,"✦",6);
                    Say(isNew
                        ?("把【"+pendingTreasureName+"】摆进小窝啦！小窝收藏 "+prefs.nestItems.Count+"/6~")
                        :("把【"+pendingTreasureName+"】擦得亮晶晶，收进小窝啦~"),4.0);
                    lifeMode="";
                    nextLifeAt=Now+random.Next(30,50);
                });
            }
            return true;
        }

        if(lifeMode=="chase"){
            double age=t-lifeStarted;
            double sway=Math.Sin(age*4.6);
            animLiftX=sway*22.0;
            animLiftY=-Math.Abs(Math.Sin(age*5.4))*22.0;
            animLean=sway*8.0;
            spriteId=((int)(age*4)%2==0)?10:7;
            if(t>=lifePulseAt){
                lifePulseAt=t+0.55;
                Burst(Width*0.5+sway*28,Height-prefs.size*0.75,"○",2);
            }
            if(t>=lifeUntil){
                lifeMode="";
                ClickTone(pop);
                hopVy=-150;squashVel+=2.6;
                Pose(15,2.4);
                Burst(Width*0.5,Height-prefs.size*0.65,"✦",8);
                Say(Pick("chase",chaseLines),3.4);
                nextLifeAt=Now+random.Next(26,46);
            }
            return true;
        }

        // 3) Schedule next autonomous random event when free
        if(canStartNew && activity=="" && music==null && t>=until && t>=nextLifeAt && (!pet.IsMouseOver || t-lastStroke>4.5)){
            nextLifeAt=t+random.Next(32,56);
            TriggerRandomLifeEvent(false);
        }

        return false;
    }
}
