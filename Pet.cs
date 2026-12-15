using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using IOPath=System.IO.Path;

partial class Pet : Window {
    const string console="http://127.0.0.1:3092/";
    static readonly string home=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string settings=IOPath.Combine(home,"pet.json");
    static readonly HttpClient http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(4)};
    static readonly JavaScriptSerializer json=new JavaScriptSerializer();
    static readonly FontFamily uiFont=new FontFamily("HarmonyOS Sans SC, YouYuan, Microsoft YaHei UI");
    public class Prefs {
        public double x=-1,y=-1;
        public int size=204;
        public bool pinned=true, idle=true, effects=true, clickSounds=true;
        public string skin="claude";
        public bool fabric=true,voiceReplies=true;
        public int best=0;
        public bool life=true;
        public int nestLevel=0;
        public double nestX=-1,nestY=-1;
        public List<string> nestItems=new List<string>();
    }
    public class Line { public string role,content; }
    public class Answer {
        public string text {get;set;}
        public string error {get;set;}
        public string origin {get;set;}
        public string mood {get;set;}
        public string current {get;set;}
        public string speech {get;set;}
        public string style {get;set;}
    }
    Prefs prefs=new Prefs();
    readonly List<Line> history=new List<Line>();
    readonly BitmapSource[] sprites=new BitmapSource[16];
    readonly SingerImage pet=new SingerImage{Stretch=Stretch.Uniform,Cursor=Cursors.Hand};
    readonly ScaleTransform breath=new ScaleTransform();
    readonly TranslateTransform lift=new TranslateTransform();
    readonly TextBlock words=new TextBlock{
        TextWrapping=TextWrapping.Wrap,
        FontFamily=uiFont,
        FontSize=13.8,
        FontWeight=FontWeights.Medium,
        LineHeight=22,
        LineStackingStrategy=LineStackingStrategy.BlockLineHeight,
        Foreground=Brush("#1B366B")
    };
    readonly TextBlock placeholder=new TextBlock{
        Text="和大肥鱼说点什么…",
        FontFamily=uiFont,
        FontSize=13,
        Foreground=Brush("#8CA5CC"),
        VerticalAlignment=VerticalAlignment.Center,
        Margin=new Thickness(4,0,0,0),
        IsHitTestVisible=false
    };
    readonly TextBox input=new TextBox{
        MaxLength=360,
        FontFamily=uiFont,
        FontSize=13.5,
        FontWeight=FontWeights.Medium,
        Foreground=Brush("#1B366B"),
        CaretBrush=Brush("#3E8BFF"),
        SelectionBrush=Brush("#9CC8FF"),
        BorderThickness=new Thickness(0),
        Background=Brushes.Transparent,
        VerticalContentAlignment=VerticalAlignment.Center,
        Padding=new Thickness(2,2,4,2)
    };
    readonly StackPanel panel=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center};
    readonly Grid talk=new Grid{Visibility=Visibility.Collapsed,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(10,8,10,2)};
    readonly Border talkCard=new Border();
    readonly ScrollViewer talkScroll=new ScrollViewer{MaxHeight=108,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    readonly Canvas talkTail=new Canvas{Width=22,Height=10,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,-1.8,0,0),IsHitTestVisible=false};
    TextBlock talkBadge;
    System.Windows.Shapes.Path talkTailFill,talkTailStroke;
    Border sendBtn,listenBtn,dismissBtn;
    readonly ScaleTransform talkScale=new ScaleTransform(1,1);
    readonly TranslateTransform talkShift=new TranslateTransform(0,0);
    readonly Border editor=new Border();
    readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
    readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly DispatcherTimer tick=new DispatcherTimer();
    readonly DispatcherTimer tap=new DispatcherTimer();
    readonly Random random=new Random();
    string mood="摸鱼";
    string lastSpoken="";
    bool online,sleep,busy,drag,checking,talkHiding;
    int reaction=-1,shown=-1;
    double until,hideAt,nextIdle,started;
    Point down,lastClickPos;
    double priorX,priorY;
    static SolidColorBrush Brush(string hex){return (SolidColorBrush)new BrushConverter().ConvertFromString(hex);}
    static DropShadowEffect SoftShadow(double opacity){
        return new DropShadowEffect{
            Color=Color.FromRgb(40,90,180),
            BlurRadius=16,
            ShadowDepth=4,
            Direction=270,
            Opacity=opacity
        };
    }
    static LinearGradientBrush BubbleFill(){
        var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
        g.GradientStops.Add(new GradientStop(Color.FromArgb(250,255,255,255),0.0));
        g.GradientStops.Add(new GradientStop(Color.FromArgb(247,243,249,255),0.56));
        g.GradientStops.Add(new GradientStop(Color.FromArgb(245,229,242,255),1.0));
        return g;
    }
    static LinearGradientBrush BubbleStroke(){
        var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
        g.GradientStops.Add(new GradientStop(Color.FromRgb(148,204,255),0.0));
        g.GradientStops.Add(new GradientStop(Color.FromRgb(92,154,248),0.55));
        g.GradientStops.Add(new GradientStop(Color.FromRgb(124,202,255),1.0));
        return g;
    }
    static LinearGradientBrush SendFill(bool hot){
        var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
        g.GradientStops.Add(new GradientStop(hot?Color.FromRgb(56,126,255):Color.FromRgb(74,140,255),0.0));
        g.GradientStops.Add(new GradientStop(hot?Color.FromRgb(42,164,255):Color.FromRgb(58,176,255),1.0));
        return g;
    }
    Border PillButton(string label,bool primary,Action onClick,string tip){
        var pal=GetPalette(WarmSkin);
        var text=new TextBlock{
            Text=label,
            FontFamily=uiFont,
            FontSize=primary?12.5:15,
            FontWeight=primary?FontWeights.SemiBold:FontWeights.Medium,
            Foreground=primary?Brushes.White:pal.Muted,
            HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center
        };
        var btn=new Border{
            CornerRadius=new CornerRadius(primary?12:11),
            Padding=primary?new Thickness(11,4,11,4):new Thickness(0),
            Width=primary?Double.NaN:24,
            Height=primary?Double.NaN:24,
            Margin=primary?new Thickness(4,0,4,0):new Thickness(2,0,0,0),
            Background=primary?(System.Windows.Media.Brush)pal.AccentBg:Brushes.Transparent,
            Cursor=Cursors.Hand,
            Child=text,
            ToolTip=tip
        };
        btn.MouseEnter+=delegate{
            var p=GetPalette(WarmSkin);
            btn.Background=primary?(System.Windows.Media.Brush)p.AccentHover:p.TileHover;
            if(!primary)text.Foreground=p.Ink;
        };
        btn.MouseLeave+=delegate{
            var p=GetPalette(WarmSkin);
            btn.Background=primary?(System.Windows.Media.Brush)p.AccentBg:Brushes.Transparent;
            if(!primary)text.Foreground=p.Muted;
        };
        btn.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){
            e.Handled=true;
            onClick();
        };
        return btn;
    }
    void BuildBubbles(){
        // Speech bubble with pearlescent ocean gradient, glossy highlight, soft shadow, and curved tail.
        talk.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        talk.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var talkTransform=new TransformGroup();
        talkTransform.Children.Add(talkScale);
        talkTransform.Children.Add(talkShift);
        talk.RenderTransformOrigin=new Point(0.5,1.0);
        talk.RenderTransform=talkTransform;
        talk.Effect=SoftShadow(0.24);

        talkCard.MaxWidth=304;
        talkCard.MinWidth=78;
        talkCard.CornerRadius=new CornerRadius(18);
        talkCard.Background=BubbleFill();
        talkCard.BorderBrush=BubbleStroke();
        talkCard.BorderThickness=new Thickness(1.6);

        var cardGrid=new Grid();
        var sheen=new Border{
            Height=14,
            VerticalAlignment=VerticalAlignment.Top,
            CornerRadius=new CornerRadius(16,16,10,10),
            Margin=new Thickness(2,1,2,0),
            IsHitTestVisible=false,
            Background=new LinearGradientBrush(Color.FromArgb(175,255,255,255),Color.FromArgb(0,255,255,255),90)
        };
        var body=new DockPanel{Margin=new Thickness(14,10,15,10)};
        talkBadge=new TextBlock{
            Text="✦",
            FontFamily=uiFont,
            FontSize=11,
            Foreground=Brush("#4FA4FF"),
            VerticalAlignment=VerticalAlignment.Top,
            Margin=new Thickness(0,4.5,7,0)
        };
        DockPanel.SetDock(talkBadge,Dock.Left);
        body.Children.Add(talkBadge);
        talkScroll.Content=words;
        body.Children.Add(talkScroll);
        cardGrid.Children.Add(sheen);
        cardGrid.Children.Add(body);
        talkCard.Child=cardGrid;
        Grid.SetRow(talkCard,0);
        talk.Children.Add(talkCard);

        // Seamless curved tail beneath the speech bubble.
        talkTailFill=new System.Windows.Shapes.Path{
            Fill=Brush("#F5E5F2FF"),
            Data=Geometry.Parse("M 1,0 L 21,0 Q 15.5,2.5 12.2,8.6 Q 11,10.2 9.8,8.6 Q 6.5,2.5 1,0 Z")
        };
        talkTailStroke=new System.Windows.Shapes.Path{
            Stroke=Brush("#6EA8F8"),
            StrokeThickness=1.55,
            StrokeStartLineCap=PenLineCap.Round,
            StrokeEndLineCap=PenLineCap.Round,
            StrokeLineJoin=PenLineJoin.Round,
            Data=Geometry.Parse("M 1.5,0.4 Q 6.6,2.8 9.8,8.6 Q 11,10.1 12.2,8.6 Q 15.4,2.8 20.5,0.4")
        };
        talkTail.Children.Add(talkTailFill);
        talkTail.Children.Add(talkTailStroke);
        Grid.SetRow(talkTail,1);
        talk.Children.Add(talkTail);

        // Matching ocean-frosted chat editor bar.
        editor.Width=304;
        editor.CornerRadius=new CornerRadius(18);
        editor.Background=BubbleFill();
        editor.BorderBrush=BubbleStroke();
        editor.BorderThickness=new Thickness(1.6);
        editor.Padding=new Thickness(12,6,8,6);
        editor.Margin=new Thickness(10,4,10,6);
        editor.Visibility=Visibility.Collapsed;
        editor.Effect=SoftShadow(0.22);

        var row=new DockPanel();
        dismissBtn=PillButton("×",false,CloseChat,"收起聊天  Esc");
        DockPanel.SetDock(dismissBtn,Dock.Right);
        row.Children.Add(dismissBtn);
        sendBtn=PillButton("发送",true,Send,"发送消息  Enter");
        DockPanel.SetDock(sendBtn,Dock.Right);
        row.Children.Add(sendBtn);
        listenBtn=PillButton("说话",false,ToggleMic,"点击说话，停顿后自动识别。也可以说“跳个舞”“打开衣橱”“回小窝”");
        listenBtn.Width=40;DockPanel.SetDock(listenBtn,Dock.Right);row.Children.Add(listenBtn);
        var inputBox=new Grid{VerticalAlignment=VerticalAlignment.Center};
        inputBox.Children.Add(placeholder);
        inputBox.Children.Add(input);
        row.Children.Add(inputBox);
        input.TextChanged+=delegate{
            placeholder.Visibility=String.IsNullOrEmpty(input.Text)?Visibility.Visible:Visibility.Collapsed;
        };
        editor.Child=row;
    }
    void ApplyBubbleTheme(){
        if(talkBadge==null)return;
        bool warm=WarmSkin;
        var pal=GetPalette(warm);
        talkCard.Background=pal.CardBg;
        talkCard.BorderBrush=pal.CardBorder;
        talk.Effect=new DropShadowEffect{Color=pal.ShadowColor,BlurRadius=16,ShadowDepth=4,Direction=270,Opacity=0.24};
        talkBadge.Foreground=pal.AccentInk;
        words.Foreground=pal.Ink;
        talkTailFill.Fill=Brush(warm?"#F8F8E9DC":"#F8E3F0FF");
        talkTailStroke.Stroke=Brush(warm?"#DF956B":"#6EA8F8");
        editor.Background=pal.CardBg;
        editor.BorderBrush=pal.CardBorder;
        editor.Effect=new DropShadowEffect{Color=pal.ShadowColor,BlurRadius=16,ShadowDepth=4,Direction=270,Opacity=0.22};
        input.Foreground=pal.Ink;
        input.CaretBrush=pal.AccentInk;
        placeholder.Foreground=pal.Muted;
        if(sendBtn!=null)sendBtn.Background=pal.AccentBg;
        if(listenBtn!=null && listenBtn.Child is TextBlock)((TextBlock)listenBtn.Child).Foreground=pal.Muted;
        if(dismissBtn!=null && dismissBtn.Child is TextBlock)((TextBlock)dismissBtn.Child).Foreground=pal.Muted;
        ApplySlimScrollBar(talkScroll,warm?"#D98A62":"#6CA9F7");
    }
    static Stream Asset(string file){return Assembly.GetExecutingAssembly().GetManifestResourceStream(file);}
    double Now {get{return clock.Elapsed.TotalSeconds;}}
    public Pet(){
        try{prefs=json.Deserialize<Prefs>(File.ReadAllText(settings))??new Prefs();}catch{}
        if(prefs.size!=148 && prefs.size!=268) prefs.size=204;
        Title="大肥鱼桌宠"; WindowStyle=WindowStyle.None; AllowsTransparency=true; Background=Brushes.Transparent;
        ResizeMode=ResizeMode.NoResize; ShowInTaskbar=false; Topmost=prefs.pinned; ShowActivated=false;
        FontFamily=uiFont; Width=340; UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(this,TextRenderingMode.ClearType);
        var sheet=new BitmapImage();
        using(var s=Asset("whale.png")){
            sheet.BeginInit();sheet.CacheOption=BitmapCacheOption.OnLoad;sheet.StreamSource=s;sheet.EndInit();
        }
        int w=sheet.PixelWidth/2,h=sheet.PixelHeight/2;
        for(int i=0;i<4;i++){
            sprites[i]=new CroppedBitmap(sheet,new Int32Rect(i%2*w,i/2*h,w,h));
            sprites[i].Freeze();
        }
        RenderOptions.SetBitmapScalingMode(pet,BitmapScalingMode.HighQuality);
        var move=new TransformGroup();
        move.Children.Add(breath);
        move.Children.Add(lean);
        move.Children.Add(dangle);
        move.Children.Add(lift);
        pet.RenderTransformOrigin=new Point(.5,.90);
        pet.RenderTransform=move;
        pet.Margin=new Thickness(0,6,0,6);
        pet.ToolTip="点点不同部位有惊喜  ·  拖拽甩动回弹  ·  滚轮跳舞  ·  双击聊天  ·  中键按住说话  ·  右键换装与点歌";
        BuildBubbles();
        panel.Children.Add(talk);panel.Children.Add(editor);panel.Children.Add(pet);SetupPlay();LoadWardrobe();SetupVoice();SetupLife();
        SetSize(prefs.size);
        Rect area=SystemParameters.WorkArea;
        Left=prefs.x==-1?area.Right-Width-12:prefs.x;
        Top=prefs.y==-1?area.Bottom-Height-8:prefs.y;
        Clamp();
        tap.Interval=TimeSpan.FromMilliseconds(Math.Min(250,Forms.SystemInformation.DoubleClickTime));
        tap.Tick+=delegate{tap.Stop();TouchAt(lastClickPos);};
        pet.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
            ClosePetMenu();
            if(e.ClickCount==2){tap.Stop();ClickTone(chime);Chat();return;}
            lastClickPos=e.GetPosition(pet);
            down=PointToScreen(e.GetPosition(this));
            priorX=Left;priorY=Top;drag=false;
            OnGrabStart(down);
            pet.CaptureMouse();
        };
        pet.MouseMove+=delegate(object sender,MouseEventArgs e){
            if(!pet.IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed)return;
            Point screen=PointToScreen(e.GetPosition(this));
            var delta=screen-down;
            if(!drag && delta.Length>5){
                drag=true;
                tap.Stop();
                OnDragBegin(screen);
            }
            if(!drag)return;
            var shift=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(delta);
            double nextLeft=priorX+shift.X,nextTop=priorY+shift.Y;
            ApplyDragNestMagnet(ref nextLeft,ref nextTop);
            Left=nextLeft;Top=nextTop;
            OnDragMove(screen);
        };
        pet.MouseLeftButtonUp+=delegate{
            if(!pet.IsMouseCaptured)return;
            pet.ReleaseMouseCapture();
            if(drag){
                drag=false;
                OnDragRelease();
            }else{
                tap.Start();
            }
        };
        pet.MouseRightButtonUp+=delegate{ShowPetMenu();};
        KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.Escape){ClosePetMenu();StopPlay();CloseChat();}
            if(e.Key==Key.Enter && editor.IsVisible){Send();e.Handled=true;}
        };
        tray.Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
        tray.ContextMenuStrip=menu; tray.DoubleClick+=delegate{Restore();};
        menu.Opening+=delegate{BuildMenu();};
        BuildMenu();
        tick.Interval=TimeSpan.FromMilliseconds(16);tick.Tick+=delegate{Animate();};
        Closed+=delegate{CloseNest();ClosePetMenu();CancelMic();Save();tray.Visible=false;tray.Dispose();StopSong();menu.Dispose();drop.Dispose();chime.Dispose();pop.Dispose();};
        IsVisibleChanged+=delegate{if(IsVisible){lastTick=Now;tick.Start();if(prefs.life && prefs.nestLevel>0)EnsureNestShown(false);}else{if(wardrobe!=null)wardrobe.Close();HideNest();CancelLife();ClosePetMenu();CancelMic();tick.Stop();tap.Stop();StopPlay();StopSong();}};
        lastTick=Now;
        Animate();
    }
    void SetSize(int n){
        double oldW=Width,oldSize=prefs.size;
        double newW=Math.Max(340,n+136);
        if(!double.IsNaN(Left) && !double.IsNaN(oldW))Left+=(oldW-newW)*0.5;
        if(!double.IsNaN(Top))Top+=prefs.size-n;
        prefs.size=n;Width=newW;pet.Width=pet.Height=n;Height=n+230;
        dangle.CenterX=0;
        dangle.CenterY=-n*0.68;
        ReseatIfDocked();
        if(walking){
            Clamp();
            StartWalk(walkTargetX+(oldW-newW)*.5,walkTargetY+oldSize-n,walkSpeed,walkOnArrive);
        }
    }
    void Clamp(){
        Rect a=SystemParameters.WorkArea;
        Left=Math.Max(a.Left,Math.Min(a.Right-Width,Left));
        Top=Math.Max(a.Top,Math.Min(a.Bottom-Height,Top));
    }
    void Save(){try{prefs.x=Left;prefs.y=Top;File.WriteAllText(settings,json.Serialize(prefs));}catch{}}
    void HideTalkImmediate(){
        talkHiding=false;
        talk.BeginAnimation(OpacityProperty,null);
        talkScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
        talkScale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
        talkShift.BeginAnimation(TranslateTransform.YProperty,null);
        talk.Opacity=1;talkScale.ScaleX=1;talkScale.ScaleY=1;talkShift.Y=0;
        talk.Visibility=Visibility.Collapsed;
        lastSpoken="";
    }
    void BeginFadeTalk(){
        if(talkHiding || talk.Visibility!=Visibility.Visible)return;
        talkHiding=true;
        var dur=TimeSpan.FromMilliseconds(220);
        var fade=new DoubleAnimation(talk.Opacity,0,dur){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseIn}};
        fade.Completed+=delegate{
            if(!talkHiding)return;
            HideTalkImmediate();
        };
        talk.BeginAnimation(OpacityProperty,fade);
        talkShift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,-5,dur){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseIn}});
    }
    void Say(string text,double duration){
        bool fresh=!talk.IsVisible || talkHiding || text!=lastSpoken;
        talkHiding=false;
        words.Text=text;
        lastSpoken=text;
        talkTail.Visibility=editor.IsVisible?Visibility.Collapsed:Visibility.Visible;
        talk.Visibility=Visibility.Visible;
        talkScroll.ScrollToTop();
        hideAt=Now+duration;
        if(fresh){
            talk.BeginAnimation(OpacityProperty,null);
            talkScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
            talkScale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
            talkShift.BeginAnimation(TranslateTransform.YProperty,null);
            var popDur=TimeSpan.FromMilliseconds(240);
            var back=new BackEase{Amplitude=0.45,EasingMode=EasingMode.EaseOut};
            var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
            talk.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(160)){EasingFunction=ease});
            talkScale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(0.84,1.0,popDur){EasingFunction=back});
            talkScale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(0.84,1.0,popDur){EasingFunction=back});
            talkShift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(8,0,popDur){EasingFunction=ease});
        }else{
            talk.BeginAnimation(OpacityProperty,null);
            talk.Opacity=1;
        }
    }
    void Pose(int id,double seconds){
        activity="";
        reaction=id;started=Now;until=Now+seconds;nextIdle=until+random.Next(16,34);Animate();
    }
    void Touch(){
        TouchAt(new Point(prefs.size*0.5,prefs.size*0.36));
    }
    void Sleep(bool value){
        CancelLife();CancelMic();StopPlay();StopSong();sleep=value;editor.Visibility=Visibility.Collapsed;
        squashVel+=value?-2.0:2.8;
        Pose(value?3:1,3);Say(value?"我先眯一会儿，晚安呀。":"爸爸，我在这儿呢！",3.5);
    }
    static int Face(string s){
        switch((s??"").Split('（','(')[0]){
            case "开心":case "得意":case "惊讶":case "干饭":return 1;
            case "温柔":case "害羞":return 2;
            case "困":return 3;
            default:return 0;
        }
    }
    void Animate(){
        double t=Now;
        UpdateVoiceWait(t);
        if(t>hideAt && !editor.IsVisible)BeginFadeTalk();
        int id=Frame(t);
        DrawRig(t,id);
    }
    async void Sync(){
        if(checking)return;
        checking=true;
        try{
            var result=json.Deserialize<Answer>(await http.GetStringAsync(console+"api/mood"));
            string current=result.current??"摸鱼";
            if(current!=mood && music==null && !busy && !playing && !editor.IsVisible && Now>=until)Pose(Face(current),2.6);
            mood=current;online=true;
        }catch{online=false;mood="摸鱼";}
        finally{checking=false;}
        tray.Text=online?"大肥鱼  ·  "+mood:"大肥鱼  ·  离线陪伴";
    }
    void Restore(){Show();Clamp();Activate();}
    void CloseChat(){
        CancelMic();
        editor.Visibility=Visibility.Collapsed;
        HideTalkImmediate();
        input.Clear();Pose(0,1);
    }
    void Chat(){
        CancelLife();StopPlay();Restore();sleep=false;editor.Visibility=Visibility.Visible;
        talkTail.Visibility=Visibility.Collapsed;
        if(!busy)Say(history.Count>0?history[history.Count-1].content:"爸爸，想聊点什么呀？",6);
        input.Focus();Keyboard.Focus(input);
    }
    CancellationTokenSource voiceChat;
    void CancelVoiceChat(){
        var pending=voiceChat;
        if(pending==null)return;
        voiceChat=null;
        busy=false;
        input.IsReadOnly=false;
        pending.Cancel();
    }
    static Answer Request(string payload,CancellationToken token){
        const int budgetMs=62000;
        var clock=Stopwatch.StartNew();
        var answer=RunChat(payload,token,null,budgetMs);
        Uri target;
        if(answer.error!="network" || !Uri.TryCreate(answer.origin,UriKind.Absolute,out target)
            || target.Scheme!="https" || target.IsLoopback)return answer;
        token.ThrowIfCancellationRequested();
        var proxy=System.Net.WebRequest.GetSystemWebProxy().GetProxy(target);
        if(proxy==null || !proxy.IsLoopback || proxy.Scheme!="http" || proxy.UserInfo!="")return answer;
        int remaining=budgetMs-(int)clock.ElapsedMilliseconds;
        return remaining>1000?RunChat(payload,token,proxy,remaining):answer;
    }
    static Answer RunChat(string payload,CancellationToken token,Uri proxy,int timeoutMs){
        token.ThrowIfCancellationRequested();
        string node=Environment.GetEnvironmentVariable("FATFISH_NODE");
        if(String.IsNullOrWhiteSpace(node))node="node.exe";
        var start=new ProcessStartInfo(node,"chat.mjs"){
            WorkingDirectory=home,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
            RedirectStandardInput=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8,RedirectStandardError=true};
        if(proxy!=null){
            start.EnvironmentVariables["NODE_USE_ENV_PROXY"]="1";
            start.EnvironmentVariables["HTTPS_PROXY"]=proxy.GetLeftPart(UriPartial.Authority);
            start.EnvironmentVariables["NO_PROXY"]="127.0.0.1,localhost,::1";
        }
        using(var p=Process.Start(start))
        using(token.Register(delegate{
            try{p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        })){
            p.BeginErrorReadLine();
            byte[] bytes=Encoding.UTF8.GetBytes(payload);
            p.StandardInput.BaseStream.Write(bytes,0,bytes.Length);p.StandardInput.Close();
            var output=p.StandardOutput.ReadToEndAsync();
            if(!p.WaitForExit(timeoutMs)){p.Kill();return new Answer{error="timeout"};}
            token.ThrowIfCancellationRequested();
            return json.Deserialize<Answer>(output.Result)??new Answer{error="adapter"};
        }
    }
    static string ChatError(string code){
        switch(code){
            case "network":return "网络没连通，检查网络或代理后按回车重试。";
            case "timeout":return "模型回复超时了，按回车重试。";
            case "config":return "请在大肥鱼控制台检查聊天模型、密钥和角色卡。";
            case "balance":return "模型账户余额不足，请检查服务账户。";
            case "limit":return "请求太频繁了，稍后按回车重试。";
            case "service":return "模型服务暂时不可用，稍后按回车重试。";
            case "format":return "没读懂模型的回复，按回车再试一次。";
            default:return "本机聊天组件运行失败，请检查桌宠安装。";
        }
    }
    void Send(){SendChat(false);}
    async void SendChat(bool fromVoice){
        string text=input.Text.Trim();if(busy||mic!=null||decoding||text.Length==0)return;
        StopVoiceReply();
        var turn=fromVoice?new CancellationTokenSource():null;
        voiceChat=turn;
        var token=turn==null?CancellationToken.None:turn.Token;
        busy=true;input.Clear();input.IsReadOnly=true;
        UpdateVoiceUi();
        Say(fromVoice?"听到："+text:"想一想…",65);
        Pose(0,65);
        try{
            string payload=json.Serialize(new {text,history,mood,spoken=fromVoice && prefs.voiceReplies});
            var answer=await Task.Run(()=>Request(payload,token));
            if(token.IsCancellationRequested)return;
            if(String.IsNullOrWhiteSpace(answer.text)){
                input.Text=text;
                if(editor.IsVisible)Say(ChatError(answer.error),8);
                return;
            }
            history.Add(new Line{role="user",content=text});history.Add(new Line{role="assistant",content=answer.text});
            if(history.Count>12)history.RemoveRange(0,2);
            if(editor.IsVisible){
                Say(answer.text,12);Pose(Face(answer.mood),6);
                if(fromVoice && prefs.voiceReplies && answer.speech!="")
                    PlayVoiceReply(answer.speech??answer.text,answer.style);
            }
        }catch{
            if(token.IsCancellationRequested)return;
            input.Text=text;if(editor.IsVisible)Say(ChatError("adapter"),8);
        }finally{
            if(!token.IsCancellationRequested){
                voiceChat=null;
                busy=false;
                input.IsReadOnly=false;
                UpdateVoiceUi();
                if(editor.IsVisible)input.Focus();
            }
            if(turn!=null)turn.Dispose();
        }
    }
    void Item(string caption,Action action,bool mark=false){
        var item=new Forms.ToolStripMenuItem(caption){Checked=mark};
        item.Click+=delegate{action();};menu.Items.Add(item);
    }
    const string runKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string runName="FatFishPet";
    static string AutoStartExe(){
        string installed=IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"FatFishPet\FatFishPet.exe");
        return File.Exists(installed)?installed:Assembly.GetExecutingAssembly().Location;
    }
    static bool AutoStartEnabled(){
        try{
            using(var k=Registry.CurrentUser.OpenSubKey(runKey,false)){
                var v=k==null?null:k.GetValue(runName) as string;
                return !String.IsNullOrWhiteSpace(v);
            }
        }catch{return false;}
    }
    static bool SetAutoStart(bool enable){
        try{
            using(var k=Registry.CurrentUser.CreateSubKey(runKey)){
                if(k==null)return false;
                if(enable)k.SetValue(runName,"\""+AutoStartExe()+"\"");
                else k.DeleteValue(runName,false);
                return true;
            }
        }catch{return false;}
    }
    void BuildMenu(){
        while(menu.Items.Count>0)menu.Items[0].Dispose();
        menu.Items.Add(online?"大肥鱼  ·  "+mood:"大肥鱼  ·  离线陪伴").Enabled=false;
        Item("和她聊天",Chat);
        Item("语音互动",OpenVoiceChat);
        Item("语音回复",()=>SetVoiceReplies(!prefs.voiceReplies),prefs.voiceReplies);
        Item(sleep?"叫醒她":"让她睡会儿",()=>Sleep(!sleep));
        PlayMenu();WardrobeMenu();
        Item(prefs.nestLevel<4?"搭建 / 升级小窝":"唤她回小窝",TriggerNestAction);
        Item("触发随机桌面事件",()=>TriggerRandomLifeEvent(true));
        Item(walking?"停下脚步":"散个步",StrollAction());
        Item("桌面生活",()=>SetDesktopLife(!prefs.life),prefs.life);
        Item("始终置顶",()=>{Topmost=prefs.pinned=!prefs.pinned;SyncNestTopmost();Save();},prefs.pinned);
        bool autoStart=AutoStartEnabled();
        Item("开机自启",()=>{SetAutoStart(!autoStart);},autoStart);
        foreach(int size in new[]{148,204,268}){
            int n=size;Item(n==148?"小号":n==204?"中号":"大号",()=>{SetSize(n);Clamp();Save();},prefs.size==n);
        }
        menu.Items.Add(new Forms.ToolStripSeparator());
        Item("用反重力接手项目",OpenProject);
        Item("打开大肥鱼控制台",()=>Process.Start(console));
        Item(IsVisible?"收起到托盘":"回到桌面",()=>{if(IsVisible)Hide();else Restore();});
        Item("退出桌宠",Close);
    }
    public void Start(){
        tray.Visible=true;Show();Pose(1,2);nextIdle=Now+5;StartLifeOnLaunch();Say("我来你的桌面安家生活啦！我会自己搭小窝、出门寻宝哦~",4.4);Sync();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
        timer.Tick+=delegate{if(IsVisible)Sync();};timer.Start();
    }
    [STAThread] static void Main(string[] args){
        if(args.Length==1 && args[0]=="--handoff"){RunHandoff();return;} bool first;
        bool showWardrobe=args.Length==1 && args[0]=="--wardrobe";
        using(var closet=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\FatFishPetWardrobeV1"))
        using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\FatFishPetDesktopV1",out first)){
            if(!first){if(showWardrobe)closet.Set();else wake.Set();return;}
            var app=new Application();
            var pet=new Pet();
            var signal=ThreadPool.RegisterWaitForSingleObject(wake,delegate{pet.Dispatcher.BeginInvoke(new Action(pet.Restore));},null,-1,false);
            var wardrobeSignal=ThreadPool.RegisterWaitForSingleObject(closet,delegate{pet.Dispatcher.BeginInvoke(new Action(pet.OpenWardrobe));},null,-1,false);
            pet.Start();
            if(showWardrobe)pet.OpenWardrobe();
            app.Run();
            wardrobeSignal.Unregister(null);
            signal.Unregister(null);
        }
    }
}
