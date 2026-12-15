using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Pet {
    WardrobeWindow wardrobe;

    void OpenWardrobe(){
        ClosePetMenu();
        if(!IsVisible) Restore();
        if(wardrobe==null){
            wardrobe=new WardrobeWindow(this);
            wardrobe.Owner=this;
            wardrobe.Closed+=delegate { wardrobe=null; };
            wardrobe.Show();
            if(changingOutfit!=null){
                ShowOutfitEffect(wardrobe.PortraitFor(changingOutfit.Id),changingOutfit);
                Animate();
            }
        }
        if(wardrobe.WindowState==WindowState.Minimized) wardrobe.WindowState=WindowState.Normal;
        wardrobe.Activate();
    }

    sealed class OutfitCard : Button {
        readonly SingerImage portrait;
        readonly string skin;
        bool changing;
        readonly TextBlock action;
        readonly Border frame;
        readonly MenuPalette palette;
        readonly BitmapSource[] poses;
        readonly string title;
        readonly RotateTransform turn=new RotateTransform();
        readonly TranslateTransform travel=new TranslateTransform();
        readonly ScaleTransform stretch=new ScaleTransform();
        int previewPose=4;
        bool worn;

        public OutfitCard(string id,string displayName, BitmapSource[] images, bool warm, Action putOn){
            skin=id;
            title=displayName;
            poses=images;
            palette=GetPalette(warm);
            Cursor=Cursors.Hand;
            Margin=new Thickness(5,3,5,5);
            HorizontalContentAlignment=HorizontalAlignment.Stretch;
            VerticalContentAlignment=VerticalAlignment.Stretch;
            Template=new ControlTemplate(typeof(Button)){
                VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))
            };
            var layout=new StackPanel();
            portrait=new SingerImage{Height=148,Stretch=Stretch.Uniform,Margin=new Thickness(6,8,6,7)};
            var movement=new TransformGroup();
            movement.Children.Add(stretch);
            movement.Children.Add(turn);
            movement.Children.Add(travel);
            portrait.RenderTransformOrigin=new Point(.5,.90);
            portrait.RenderTransform=movement;
            RenderOptions.SetBitmapScalingMode(portrait,BitmapScalingMode.HighQuality);
            layout.Children.Add(portrait);
            layout.Children.Add(new TextBlock{Text=title,FontSize=17,FontWeight=FontWeights.SemiBold,
                Foreground=palette.Ink,Margin=new Thickness(10,0,10,5)});
            action=new TextBlock{FontSize=13,Margin=new Thickness(10,0,10,8)};
            layout.Children.Add(action);
            frame=new Border{CornerRadius=new CornerRadius(15),BorderThickness=new Thickness(2),
                Padding=new Thickness(5),Child=layout};
            Content=frame;
            MouseEnter+=delegate { Paint(); };
            MouseLeave+=delegate { Paint(); };
            IsKeyboardFocusedChanged+=delegate { Paint(); };
            Click+=delegate { if(!worn) putOn(); };
            SetPose(4);
            SetWorn(false);
        }

        public void SetPose(int pose){
            previewPose=pose;
            RestorePreview();
        }
        public void RestorePreview(){
            changing=false;
            portrait.Opacity=1;portrait.LowerMic();
            if(previewPose<0){PreviewSong(1,false);return;}
            portrait.Source=poses[previewPose];
            travel.X=travel.Y=turn.Angle=0;
            stretch.ScaleX=stretch.ScaleY=1;
        }
        public void PreviewSong(double time,bool effects){
            if(previewPose>=0 || changing)return;
            var s=SingPose(skin,time,null,0);
            if(portrait.Source!=poses[s.Pose])portrait.Source=poses[s.Pose];
            portrait.Perform(skin,s,effects);
            turn.Angle=s.Lean;travel.X=s.X*portrait.Height;travel.Y=s.Y*portrait.Height;
            stretch.ScaleX=1-s.Stretch*.62;stretch.ScaleY=1+s.Stretch;
        }
        public void ShowBodyPose(DressStep step,BitmapSource art,double opacity){
            changing=true;portrait.LowerMic();
            if(portrait.Source!=art)portrait.Source=art;portrait.Opacity=opacity;
            double size=portrait.Height;
            travel.X=step.X*size*.80;
            travel.Y=step.Y*size*.65;
            turn.Angle=step.Lean;
            stretch.ScaleY=1+step.Stretch;
            stretch.ScaleX=1-step.Stretch*.62;
        }
        public Image Portrait {get{return portrait;}}

        public void SetWorn(bool value){
            worn=value;
            action.Text=(worn?"✓  已穿戴":"穿上")+(previewPose<0?" · "+MicDesign.For(skin).Name:"");
            AutomationProperties.SetName(this,title+"，"+action.Text.TrimStart('✓',' '));
            Paint();
        }

        void Paint(){
            frame.Background=IsMouseOver?(System.Windows.Media.Brush)palette.TileHover:palette.CardBg;
            frame.BorderBrush=(worn || IsKeyboardFocused || IsMouseOver)?palette.AccentInk:palette.TileBorder;
            action.Foreground=worn?palette.Ink:palette.AccentInk;
        }
    }

    sealed class WardrobeWindow : Window {
        readonly Dictionary<string,OutfitCard> outfitCards=new Dictionary<string,OutfitCard>();

        public WardrobeWindow(Pet owner){
            Title="大肥鱼的衣橱";
            FontFamily=uiFont;
            Width=Math.Min(988,SystemParameters.WorkArea.Width);
            MaxHeight=SystemParameters.WorkArea.Height-16;
            SizeToContent=SizeToContent.Height;
            ResizeMode=ResizeMode.CanMinimize;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            ShowInTaskbar=false;
            Background=Brush("#FFF9F3");
            var body=new StackPanel{Margin=new Thickness(14,15,14,16)};
            var header=new DockPanel{Margin=new Thickness(6,0,6,12)};
            var pose=new ComboBox{MinWidth=82,VerticalAlignment=VerticalAlignment.Center,
                ItemsSource=new[]{"站姿","挥手","读书","唱歌"},SelectedIndex=0};
            AutomationProperties.SetName(pose,"预览动作");
            DockPanel.SetDock(pose,Dock.Right);
            header.Children.Add(pose);
            header.Children.Add(new TextBlock{Text="试穿预览",FontSize=18,FontWeight=FontWeights.SemiBold,
                Foreground=Brush("#56392F"),VerticalAlignment=VerticalAlignment.Center});
            body.Children.Add(header);
            var cards=new UniformGrid{Columns=Math.Max(1,Math.Min(5,(int)((Width-36)/175)))};
            foreach(var outfit in owner.outfits){
                var card=new OutfitCard(outfit.Id,outfit.Title,outfit.Frames,outfit.Warm,()=>owner.SetSkin(outfit.Id,true));
                outfitCards.Add(outfit.Id,card);
                cards.Children.Add(card);
            }
            body.Children.Add(cards);
            var poseIds=new[]{4,1,12,-1};
            var previewTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
            double previewStart=0;
            previewTimer.Tick+=delegate{
                if(WindowState==WindowState.Minimized || !IsVisible)return;
                double time=owner.Now-previewStart;
                foreach(var card in outfitCards.Values)card.PreviewSong(time,owner.prefs.effects);
            };
            Closed+=delegate{previewTimer.Stop();};
            pose.SelectionChanged+=delegate {
                if(pose.SelectedIndex<0)return;
                previewTimer.Stop();
                owner.StopOutfitMotion();
                int id=poseIds[pose.SelectedIndex];
                foreach(var card in outfitCards.Values)card.SetPose(id);
                SelectOutfit(owner.prefs.skin);
                if(id<0){previewStart=owner.Now-1;previewTimer.Start();}
            };
            KeyDown+=delegate(object sender, KeyEventArgs e){
                if(e.Key==Key.Escape){e.Handled=true;Close();}
            };
            Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=body};
            SelectOutfit(owner.prefs.skin);
        }

        public void SelectOutfit(string skin){
            foreach(var entry in outfitCards)entry.Value.SetWorn(entry.Key==skin);
        }
        public Image PortraitFor(string id){return outfitCards[id].Portrait;}
        public void RestorePreview(string id){outfitCards[id].RestorePreview();}
        public void ShowBodyPose(string id,DressStep step,BitmapSource art,double opacity){outfitCards[id].ShowBodyPose(step,art,opacity);}
    }
}
