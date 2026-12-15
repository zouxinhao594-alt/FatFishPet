using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Forms=System.Windows.Forms;

partial class Pet {
    Window petMenu;
    bool menuRefreshing;
    bool songsExpanded;

    sealed class MenuPalette {
        public LinearGradientBrush CardBg, CardBorder, AccentBg, AccentHover;
        public SolidColorBrush TileBg, TileHover, TileBorder, SegmentBg, Ink, Muted, AccentInk, Divider, BadgeBg, SwitchOff, DangerHover, DangerInk;
        public Color ShadowColor;
    }

    static MenuPalette GetPalette(bool warm){
        var p=new MenuPalette();
        if(warm){
            var bg=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            bg.GradientStops.Add(new GradientStop(Color.FromArgb(252,255,252,248),0.0));
            bg.GradientStops.Add(new GradientStop(Color.FromArgb(250,253,245,237),0.55));
            bg.GradientStops.Add(new GradientStop(Color.FromArgb(248,248,233,220),1.0));
            p.CardBg=bg;

            var bd=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
            bd.GradientStops.Add(new GradientStop(Color.FromRgb(242,193,159),0.0));
            bd.GradientStops.Add(new GradientStop(Color.FromRgb(219,134,93),0.55));
            bd.GradientStops.Add(new GradientStop(Color.FromRgb(238,181,143),1.0));
            p.CardBorder=bd;

            var ac=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
            ac.GradientStops.Add(new GradientStop(Color.FromRgb(220,122,78),0.0));
            ac.GradientStops.Add(new GradientStop(Color.FromRgb(236,154,102),1.0));
            p.AccentBg=ac;

            var ach=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
            ach.GradientStops.Add(new GradientStop(Color.FromRgb(206,108,65),0.0));
            ach.GradientStops.Add(new GradientStop(Color.FromRgb(228,140,88),1.0));
            p.AccentHover=ach;

            p.TileBg=Brush("#B8FFF8F2");
            p.TileHover=Brush("#FCE7D8");
            p.TileBorder=Brush("#EDD4C2");
            p.SegmentBg=Brush("#F2E1D3");
            p.Ink=Brush("#492920");
            p.Muted=Brush("#8C6A5B");
            p.AccentInk=Brush("#C6653A");
            p.Divider=Brush("#EAD4C4");
            p.BadgeBg=Brush("#FBE4D3");
            p.SwitchOff=Brush("#DFC9BA");
            p.DangerHover=Brush("#FCE0DC");
            p.DangerInk=Brush("#C74B44");
            p.ShadowColor=Color.FromRgb(108,54,32);
        }else{
            var bg=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            bg.GradientStops.Add(new GradientStop(Color.FromArgb(252,255,255,255),0.0));
            bg.GradientStops.Add(new GradientStop(Color.FromArgb(250,242,248,255),0.55));
            bg.GradientStops.Add(new GradientStop(Color.FromArgb(248,227,240,255),1.0));
            p.CardBg=bg;

            var bd=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
            bd.GradientStops.Add(new GradientStop(Color.FromRgb(150,206,255),0.0));
            bd.GradientStops.Add(new GradientStop(Color.FromRgb(92,154,248),0.55));
            bd.GradientStops.Add(new GradientStop(Color.FromRgb(126,200,255),1.0));
            p.CardBorder=bd;

            var ac=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
            ac.GradientStops.Add(new GradientStop(Color.FromRgb(74,140,255),0.0));
            ac.GradientStops.Add(new GradientStop(Color.FromRgb(58,176,255),1.0));
            p.AccentBg=ac;

            var ach=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
            ach.GradientStops.Add(new GradientStop(Color.FromRgb(56,126,255),0.0));
            ach.GradientStops.Add(new GradientStop(Color.FromRgb(42,164,255),1.0));
            p.AccentHover=ach;

            p.TileBg=Brush("#B8F7FBFF");
            p.TileHover=Brush("#DFEEFF");
            p.TileBorder=Brush("#CEE2FA");
            p.SegmentBg=Brush("#DCEBFC");
            p.Ink=Brush("#1B366B");
            p.Muted=Brush("#6682B0");
            p.AccentInk=Brush("#3378E8");
            p.Divider=Brush("#D2E4FA");
            p.BadgeBg=Brush("#DEEEFF");
            p.SwitchOff=Brush("#C5D7EE");
            p.DangerHover=Brush("#FDE2E2");
            p.DangerInk=Brush("#C94A4A");
            p.ShadowColor=Color.FromRgb(40,90,180);
        }
        return p;
    }

    static List<KeyValuePair<string,FileInfo>> ScanSongs(){
        var list=new List<KeyValuePair<string,FileInfo>>();
        var names=new HashSet<string>();
        try{
            var dir=new DirectoryInfo(voiceFolder);
            foreach(var file in dir.EnumerateFiles("*.wav").OrderByDescending(f=>f.LastWriteTimeUtc)){
                var m=Regex.Match(file.Name,@"^唱歌-(.+)-她-(\d+)秒-\d+\.wav$");
                int seconds;
                string title=System.IO.Path.GetFileNameWithoutExtension(file.Name);
                Guid speechId;
                if(Guid.TryParse(title,out speechId))continue;
                if(m.Success){
                    if(!Int32.TryParse(m.Groups[2].Value,out seconds) || seconds<=60)continue;
                    title=m.Groups[1].Value;
                }
                if(!names.Add(title))continue;
                list.Add(new KeyValuePair<string,FileInfo>(title,file));
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return list;
    }

    void ClosePetMenu(){
        if(petMenu==null)return;
        var w=petMenu;
        petMenu=null;
        try{w.Close();}catch{}
    }

    void ShowPetMenu(){
        ClosePetMenu();
        songsExpanded=false;
        var cursor=Forms.Cursor.Position;
        var pt=new Point(cursor.X,cursor.Y);
        var src=PresentationSource.FromVisual(this);
        if(src!=null && src.CompositionTarget!=null){
            pt=src.CompositionTarget.TransformFromDevice.Transform(pt);
        }
        OpenPetMenuAt(pt,true);
    }

    void RefreshOpenPetMenu(){
        if(petMenu==null)return;
        Point pos=new Point(petMenu.Left+16,petMenu.Top+16);
        menuRefreshing=true;
        try{
            var old=petMenu;
            petMenu=null;
            old.Close();
            OpenPetMenuAt(pos,false);
        }finally{
            menuRefreshing=false;
        }
    }

    void OpenPetMenuAt(Point anchor,bool animate){
        bool warm=WarmSkin;
        var pal=GetPalette(warm);
        var win=new Window{
            Title="大肥鱼菜单",
            WindowStyle=WindowStyle.None,
            AllowsTransparency=true,
            Background=Brushes.Transparent,
            ResizeMode=ResizeMode.NoResize,
            ShowInTaskbar=false,
            Topmost=true,
            SizeToContent=SizeToContent.WidthAndHeight,
            FontFamily=uiFont,
            UseLayoutRounding=true
        };
        TextOptions.SetTextFormattingMode(win,TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(win,TextRenderingMode.ClearType);

        var card=BuildMenuCard(pal,warm,win);
        var scale=new ScaleTransform(1,1);
        var shift=new TranslateTransform(0,0);
        var tg=new TransformGroup();
        tg.Children.Add(scale);
        tg.Children.Add(shift);
        card.RenderTransformOrigin=new Point(0.5,0.08);
        card.RenderTransform=tg;

        win.Content=card;
        win.KeyDown+=delegate(object s,KeyEventArgs e){
            if(e.Key==Key.Escape){ClosePetMenu();e.Handled=true;}
        };
        win.Deactivated+=delegate{
            if(!menuRefreshing && petMenu==win)ClosePetMenu();
        };
        win.Closed+=delegate{
            if(petMenu==win)petMenu=null;
        };

        // Measure to clamp neatly inside work area before showing.
        card.Measure(new Size(420,900));
        Size sz=card.DesiredSize;
        Rect area=SystemParameters.WorkArea;
        double left=anchor.X-16;
        double top=anchor.Y-16;
        if(left+sz.Width>area.Right-4)left=anchor.X-sz.Width+24;
        if(top+sz.Height>area.Bottom-4)top=area.Bottom-sz.Height-4;
        left=Math.Max(area.Left+2,Math.Min(area.Right-sz.Width-2,left));
        top=Math.Max(area.Top+2,Math.Min(area.Bottom-sz.Height-2,top));
        win.Left=left;
        win.Top=top;

        petMenu=win;
        win.Show();
        win.Activate();

        if(animate){
            var popDur=TimeSpan.FromMilliseconds(185);
            var back=new BackEase{Amplitude=0.28,EasingMode=EasingMode.EaseOut};
            var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
            card.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(130)){EasingFunction=ease});
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(0.93,1.0,popDur){EasingFunction=back});
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(0.93,1.0,popDur){EasingFunction=back});
            shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(6,0,popDur){EasingFunction=ease});
        }
    }

    Border BuildMenuCard(MenuPalette pal,bool warm,Window win){
        var outer=new Border{
            Width=258,
            CornerRadius=new CornerRadius(20),
            Background=pal.CardBg,
            BorderBrush=pal.CardBorder,
            BorderThickness=new Thickness(1.6),
            Margin=new Thickness(16),
            Effect=new DropShadowEffect{
                Color=pal.ShadowColor,
                BlurRadius=22,
                ShadowDepth=6,
                Direction=270,
                Opacity=0.26
            }
        };

        var root=new Grid();
        var sheen=new Border{
            Height=18,
            VerticalAlignment=VerticalAlignment.Top,
            CornerRadius=new CornerRadius(18,18,10,10),
            Margin=new Thickness(2,1,2,0),
            IsHitTestVisible=false,
            Background=new LinearGradientBrush(Color.FromArgb(185,255,255,255),Color.FromArgb(0,255,255,255),90)
        };

        var body=new StackPanel{Margin=new Thickness(12,11,12,11)};

        // 1) Header: status dot + title + mood pill + close glyph
        var header=new DockPanel{Margin=new Thickness(2,0,0,9)};
        var closeBtn=MakeGhostPill("×",pal.Muted,pal.TileHover,pal.Ink,delegate{ClosePetMenu();});
        closeBtn.Width=22;closeBtn.Height=22;closeBtn.CornerRadius=new CornerRadius(11);closeBtn.Padding=new Thickness(0);
        DockPanel.SetDock(closeBtn,Dock.Right);
        header.Children.Add(closeBtn);

        var titleRow=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        titleRow.Children.Add(new System.Windows.Shapes.Ellipse{
            Width=7.5,Height=7.5,
            Fill=Brush(online?"#34C78A":"#B8BFC9"),
            VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(0,1,6,0)
        });
        titleRow.Children.Add(new TextBlock{
            Text="大肥鱼",
            FontFamily=uiFont,
            FontSize=14,
            FontWeight=FontWeights.SemiBold,
            Foreground=pal.Ink,
            VerticalAlignment=VerticalAlignment.Center
        });
        var moodPill=new Border{
            CornerRadius=new CornerRadius(9),
            Background=pal.BadgeBg,
            Padding=new Thickness(7,1.5,7,2),
            Margin=new Thickness(7,0,0,0),
            VerticalAlignment=VerticalAlignment.Center,
            Child=new TextBlock{
                Text=online?mood:"离线陪伴",
                FontFamily=uiFont,
                FontSize=11,
                FontWeight=FontWeights.Medium,
                Foreground=pal.AccentInk
            }
        };
        titleRow.Children.Add(moodPill);
        header.Children.Add(titleRow);
        body.Children.Add(header);

        // 2) Primary quick actions row: Chat + Sleep/Wake
        var primaryRow=new Grid{Margin=new Thickness(0,0,0,8)};
        primaryRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        primaryRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(7)});
        primaryRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});

        var chatBtn=MakePrimaryButton("✦","和她聊天",pal,delegate{ClosePetMenu();Chat();});
        Grid.SetColumn(chatBtn,0);
        primaryRow.Children.Add(chatBtn);

        var sleepBtn=MakeTileButton(sleep?"☀":"☾",sleep?"叫醒她":"让她睡会儿",pal,delegate{ClosePetMenu();Sleep(!sleep);});
        Grid.SetColumn(sleepBtn,2);
        primaryRow.Children.Add(sleepBtn);
        body.Children.Add(primaryRow);
        var actions=new UniformGrid{Rows=1,Columns=3,Margin=new Thickness(-3,0,-3,7)};
        actions.Children.Add(MenuAction("语音互动","VoiceChat",pal,OpenVoiceChat));
        actions.Children.Add(MenuAction("衣橱","OpenWardrobe",pal,OpenWardrobe));
        actions.Children.Add(MenuAction("随机小动作","RandomIdle",pal,delegate{
            ClosePetMenu();
            PerformRandomIdle();
        }));
        body.Children.Add(actions);

        // 3) Song playing banner (if active) + expandable cover songs drawer
        if(music!=null){
            var stopSong=MakeTileButton("■","停止 · "+songTitle,pal,delegate{ClosePetMenu();StopSong();});
            stopSong.Margin=new Thickness(0,0,0,6);
            body.Children.Add(stopSong);
        }

        var songs=ScanSongs();
        var songBox=new StackPanel{Margin=new Thickness(0,0,0,7)};
        var songListHost=new Border{
            CornerRadius=new CornerRadius(12),
            Background=pal.TileBg,
            BorderBrush=pal.TileBorder,
            BorderThickness=new Thickness(1),
            Margin=new Thickness(0,5,0,0),
            Padding=new Thickness(4),
            Visibility=songsExpanded?Visibility.Visible:Visibility.Collapsed
        };
        var songChevron=new TextBlock{
            Text=songsExpanded?"▾":"▸",
            FontFamily=uiFont,
            FontSize=12,
            Foreground=pal.Muted,
            VerticalAlignment=VerticalAlignment.Center
        };
        var songHeader=new Border{
            CornerRadius=new CornerRadius(11),
            Background=pal.TileBg,
            BorderBrush=pal.TileBorder,
            BorderThickness=new Thickness(1),
            Padding=new Thickness(10,6.5,10,6.5),
            Cursor=Cursors.Hand
        };
        var shDock=new DockPanel();
        DockPanel.SetDock(songChevron,Dock.Right);
        shDock.Children.Add(songChevron);
        var countTag=new Border{
            CornerRadius=new CornerRadius(8),
            Background=pal.BadgeBg,
            Padding=new Thickness(6,1,6,1.5),
            Margin=new Thickness(0,0,6,0),
            VerticalAlignment=VerticalAlignment.Center,
            Child=new TextBlock{
                Text=songs.Count>0?(songs.Count+" 首"):"暂无",
                FontFamily=uiFont,
                FontSize=10.5,
                Foreground=pal.AccentInk
            }
        };
        DockPanel.SetDock(countTag,Dock.Right);
        shDock.Children.Add(countTag);
        var shLeft=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        shLeft.Children.Add(new TextBlock{Text="♫",FontFamily=uiFont,FontSize=12.5,Foreground=pal.AccentInk,Margin=new Thickness(0,0,6,0)});
        shLeft.Children.Add(new TextBlock{Text="点歌 · 她的翻唱",FontFamily=uiFont,FontSize=12.5,FontWeight=FontWeights.Medium,Foreground=pal.Ink});
        shDock.Children.Add(shLeft);
        songHeader.Child=shDock;
        songHeader.MouseEnter+=delegate{songHeader.Background=pal.TileHover;};
        songHeader.MouseLeave+=delegate{songHeader.Background=pal.TileBg;};
        songHeader.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){
            e.Handled=true;
            songsExpanded=!songsExpanded;
            songListHost.Visibility=songsExpanded?Visibility.Visible:Visibility.Collapsed;
            songChevron.Text=songsExpanded?"▾":"▸";
            // Keep window inside work area if expanding downward near taskbar.
            win.Dispatcher.BeginInvoke(new Action(delegate{
                Rect a=SystemParameters.WorkArea;
                if(win.Top+win.ActualHeight>a.Bottom-4)win.Top=Math.Max(a.Top+2,a.Bottom-win.ActualHeight-4);
            }),System.Windows.Threading.DispatcherPriority.Loaded);
        };

        var songStack=new StackPanel();
        if(songs.Count==0){
            songStack.Children.Add(new TextBlock{
                Text="暂无翻唱成品",
                FontFamily=uiFont,FontSize=12,Foreground=pal.Muted,
                Margin=new Thickness(8,5,8,5)
            });
        }else{
            foreach(var entry in songs){
                string title=entry.Key;
                FileInfo file=entry.Value;
                var row=new Border{
                    CornerRadius=new CornerRadius(8),
                    Padding=new Thickness(8,5,8,5),
                    Background=Brushes.Transparent,
                    Cursor=Cursors.Hand,
                    Child=new TextBlock{
                        Text="♪  "+title,
                        FontFamily=uiFont,FontSize=12,Foreground=pal.Ink,
                        TextTrimming=TextTrimming.CharacterEllipsis
                    }
                };
                row.MouseEnter+=delegate{row.Background=pal.TileHover;};
                row.MouseLeave+=delegate{row.Background=Brushes.Transparent;};
                row.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){
                    e.Handled=true;
                    ClosePetMenu();
                    Sing(file,title);
                };
                songStack.Children.Add(row);
            }
        }
        var sv=new ScrollViewer{
            MaxHeight=126,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            Content=songStack
        };
        ApplySlimScrollBar(sv,warm?"#D98A62":"#6CA9F7");
        songListHost.Child=sv;
        songBox.Children.Add(songHeader);
        songBox.Children.Add(songListHost);
        body.Children.Add(songBox);

        // 4) 2x2 Interactive Fun Grid
        var funGrid=new Grid{Margin=new Thickness(0,0,0,9)};
        funGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        funGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(6)});
        funGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        funGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        funGrid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(6)});
        funGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});

        var bSwing=MakeTileButton("♪","鲸尾摆摆舞",pal,delegate{ClosePetMenu();BeginMove("swing",false);});
        Grid.SetRow(bSwing,0);Grid.SetColumn(bSwing,0);funGrid.Children.Add(bSwing);

        var bDance=MakeTileButton("✦","星光跳跳舞",pal,delegate{ClosePetMenu();BeginMove("dance",false);});
        Grid.SetRow(bDance,0);Grid.SetColumn(bDance,2);funGrid.Children.Add(bDance);

        var bSnack=MakeTileButton("♥","喂甜甜圈",pal,delegate{ClosePetMenu();BeginMove("snack",false);});
        Grid.SetRow(bSnack,2);Grid.SetColumn(bSnack,0);funGrid.Children.Add(bSnack);

        var bBubble=MakeTileButton(playing?"■":"○",playing?"结束戳泡泡":"戳泡泡 · 15秒",pal,delegate{
            ClosePetMenu();
            if(playing)StopPlay();else StartGame();
        });
        Grid.SetRow(bBubble,2);Grid.SetColumn(bBubble,2);funGrid.Children.Add(bBubble);
        body.Children.Add(funGrid);

        // Desktop life shortcuts
        var lifeRow=new UniformGrid{Rows=1,Columns=3,Margin=new Thickness(-3,0,-3,9)};
        string nestCap=prefs.nestLevel==0?"搭小窝":(prefs.nestLevel<4?"升级小窝":"回小窝");
        var bNest=MenuAction(nestCap,"Nest",pal,delegate{ClosePetMenu();TriggerNestAction();});
        bNest.ToolTip="小窝等级 "+prefs.nestLevel+" / 4";
        lifeRow.Children.Add(bNest);
        var stroll=StrollAction();
        lifeRow.Children.Add(MenuAction(walking?"停下脚步":"散个步","Stroll",pal,delegate{ClosePetMenu();stroll();}));
        lifeRow.Children.Add(MenuAction("随机事件","RandomLife",pal,delegate{ClosePetMenu();TriggerRandomLifeEvent(true);}));
        body.Children.Add(lifeRow);

        body.Children.Add(MakeDivider(pal));

        // 5) Wardrobe & Size Segmented Controls
        var quickRow=new DockPanel{Margin=new Thickness(2,2,0,4)};
        quickRow.Children.Add(new TextBlock{Text="换装",Width=38,Foreground=pal.Muted,
            VerticalAlignment=VerticalAlignment.Center});
        var quickOutfit=new ComboBox{
            ItemsSource=outfits.Select(outfit=>outfit.Title).ToArray(),
            SelectedIndex=Array.FindIndex(outfits,outfit=>outfit.Id==prefs.skin),
            MaxDropDownHeight=240
        };
        System.Windows.Automation.AutomationProperties.SetName(quickOutfit,"快速换装");
        quickOutfit.SelectionChanged+=delegate{
            int index=quickOutfit.SelectedIndex;
            if(index<0 || outfits[index].Id==prefs.skin)return;
            SetSkin(outfits[index].Id,true);
            ClosePetMenu();
        };
        quickRow.Children.Add(quickOutfit);
        body.Children.Add(quickRow);

        body.Children.Add(MakeSegmentRow("体型",pal,new[]{
            new KeyValuePair<string,bool>("小号",prefs.size==148),
            new KeyValuePair<string,bool>("中号",prefs.size==204),
            new KeyValuePair<string,bool>("大号",prefs.size==268)
        },delegate(int idx){
            int n=idx==0?148:(idx==1?204:268);
            SetSize(n);Clamp();Save();
            RefreshOpenPetMenu();
        }));

        body.Children.Add(MakeDivider(pal));

        // 6) Modern Sliding Toggle Switches
        body.Children.Add(MakeSwitchRow("桌面生活与小窝",prefs.life,pal,delegate(bool on){
            SetDesktopLife(on);
        }));
        body.Children.Add(MakeSwitchRow("发梢与衣摆物理",prefs.fabric,pal,delegate(bool on){
            prefs.fabric=on;ResetRig();Animate();Save();
        }));
        body.Children.Add(MakeSwitchRow("挂机小动作",prefs.idle,pal,SetIdleEnabled));
        body.Children.Add(MakeSwitchRow("语音回复",prefs.voiceReplies,pal,SetVoiceReplies));
        body.Children.Add(MakeSwitchRow("互动特效",prefs.effects,pal,SetInteractionEffects));
        body.Children.Add(MakeSwitchRow("点击音效",prefs.clickSounds,pal,delegate(bool on){
            prefs.clickSounds=on;Save();if(on)ClickTone(drop);
        }));
        body.Children.Add(MakeSwitchRow("始终置顶",prefs.pinned,pal,delegate(bool on){
            Topmost=prefs.pinned=on;SyncNestTopmost();Save();
        }));
        body.Children.Add(MakeSwitchRow("开机自启",AutoStartEnabled(),pal,delegate(bool on){
            SetAutoStart(on);
        }));

        body.Children.Add(MakeDivider(pal));

        // 7) Footer Utility Bar
        var footer=new UniformGrid{Rows=1,Columns=4,Margin=new Thickness(0,2,0,0)};
        footer.Children.Add(MakeFooterBtn("接手项目","用反重力接手项目",pal,false,delegate{ClosePetMenu();OpenProject();}));
        footer.Children.Add(MakeFooterBtn("控制台","打开大肥鱼控制台",pal,false,delegate{ClosePetMenu();Process.Start(console);}));
        footer.Children.Add(MakeFooterBtn(IsVisible?"托盘":"桌面",IsVisible?"收起到托盘":"回到桌面",pal,false,delegate{
            ClosePetMenu();if(IsVisible)Hide();else Restore();
        }));
        footer.Children.Add(MakeFooterBtn("退出","退出桌宠",pal,true,delegate{ClosePetMenu();Close();}));
        body.Children.Add(footer);

        root.Children.Add(sheen);
        root.Children.Add(body);
        outer.Child=root;
        return outer;
    }

    static Button MenuAction(string title,string id,MenuPalette pal,Action click){
        var button=new Button{
            Content=title,FontFamily=uiFont,FontWeight=FontWeights.SemiBold,
            Background=pal.TileBg,Foreground=pal.Ink,BorderBrush=pal.TileBorder,
            Padding=new Thickness(2,4,2,4),FontSize=12,Margin=new Thickness(3,0,3,0),Cursor=Cursors.Hand
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(button,id);
        button.Click+=delegate{click();};
        return button;
    }

    static Border MakeDivider(MenuPalette pal){
        return new Border{Height=1,Background=pal.Divider,Margin=new Thickness(2,5,2,6),Opacity=0.85};
    }

    static Border MakePrimaryButton(string icon,string label,MenuPalette pal,Action onClick){
        var sp=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        sp.Children.Add(new TextBlock{Text=icon,FontFamily=uiFont,FontSize=11.5,Foreground=Brushes.White,Margin=new Thickness(0,0,5,0),VerticalAlignment=VerticalAlignment.Center});
        sp.Children.Add(new TextBlock{Text=label,FontFamily=uiFont,FontSize=12.5,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center});
        var b=new Border{
            CornerRadius=new CornerRadius(12),
            Padding=new Thickness(8,7,8,7),
            Background=pal.AccentBg,
            Cursor=Cursors.Hand,
            Child=sp
        };
        b.MouseEnter+=delegate{b.Background=pal.AccentHover;};
        b.MouseLeave+=delegate{b.Background=pal.AccentBg;};
        b.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){e.Handled=true;onClick();};
        return b;
    }

    static Border MakeTileButton(string icon,string label,MenuPalette pal,Action onClick){
        var sp=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        sp.Children.Add(new TextBlock{Text=icon,FontFamily=uiFont,FontSize=11.5,Foreground=pal.AccentInk,Margin=new Thickness(0,0,5,0),VerticalAlignment=VerticalAlignment.Center});
        sp.Children.Add(new TextBlock{Text=label,FontFamily=uiFont,FontSize=12,FontWeight=FontWeights.Medium,Foreground=pal.Ink,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
        var b=new Border{
            CornerRadius=new CornerRadius(11),
            Padding=new Thickness(7,6.5,7,6.5),
            Background=pal.TileBg,
            BorderBrush=pal.TileBorder,
            BorderThickness=new Thickness(1),
            Cursor=Cursors.Hand,
            Child=sp
        };
        b.MouseEnter+=delegate{b.Background=pal.TileHover;};
        b.MouseLeave+=delegate{b.Background=pal.TileBg;};
        b.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){e.Handled=true;onClick();};
        return b;
    }

    static Border MakeGhostPill(string label,SolidColorBrush fg,SolidColorBrush hoverBg,SolidColorBrush hoverFg,Action onClick){
        var tb=new TextBlock{
            Text=label,FontFamily=uiFont,FontSize=14,FontWeight=FontWeights.Medium,Foreground=fg,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center
        };
        var b=new Border{CornerRadius=new CornerRadius(10),Background=Brushes.Transparent,Cursor=Cursors.Hand,Child=tb};
        b.MouseEnter+=delegate{b.Background=hoverBg;tb.Foreground=hoverFg;};
        b.MouseLeave+=delegate{b.Background=Brushes.Transparent;tb.Foreground=fg;};
        b.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){e.Handled=true;onClick();};
        return b;
    }

    static DockPanel MakeSegmentRow(string title,MenuPalette pal,KeyValuePair<string,bool>[] items,Action<int> onPick){
        var row=new DockPanel{Margin=new Thickness(2,2,0,4)};
        var lbl=new TextBlock{
            Text=title,FontFamily=uiFont,FontSize=12,FontWeight=FontWeights.Medium,Foreground=pal.Muted,
            VerticalAlignment=VerticalAlignment.Center,Width=38
        };
        DockPanel.SetDock(lbl,Dock.Left);
        row.Children.Add(lbl);

        var track=new Border{
            CornerRadius=new CornerRadius(10),
            Background=pal.SegmentBg,
            Padding=new Thickness(2.5)
        };
        var grid=new UniformGrid{Rows=1,Columns=items.Length};
        for(int i=0;i<items.Length;i++){
            int idx=i;
            bool active=items[i].Value;
            var tb=new TextBlock{
                Text=items[i].Key,
                FontFamily=uiFont,
                FontSize=11.5,
                FontWeight=active?FontWeights.SemiBold:FontWeights.Medium,
                Foreground=active?Brushes.White:pal.Ink,
                HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center
            };
            var pill=new Border{
                CornerRadius=new CornerRadius(8),
                Padding=new Thickness(4,4,4,4),
                Background=active?(System.Windows.Media.Brush)pal.AccentBg:Brushes.Transparent,
                Cursor=Cursors.Hand,
                Child=tb
            };
            if(!active){
                pill.MouseEnter+=delegate{pill.Background=pal.TileHover;};
                pill.MouseLeave+=delegate{pill.Background=Brushes.Transparent;};
            }
            pill.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){e.Handled=true;onPick(idx);};
            grid.Children.Add(pill);
        }
        track.Child=grid;
        row.Children.Add(track);
        return row;
    }

    static Border MakeSwitchRow(string label,bool initial,MenuPalette pal,Action<bool> onChange){
        bool state=initial;
        var knob=new System.Windows.Shapes.Ellipse{
            Width=13,Height=13,
            Fill=Brushes.White,
            HorizontalAlignment=state?HorizontalAlignment.Right:HorizontalAlignment.Left,
            VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(2,0,2,0),
            Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=3,ShadowDepth=1,Opacity=0.18}
        };
        var track=new Border{
            Width=32,Height=17,
            CornerRadius=new CornerRadius(8.5),
            Background=state?(System.Windows.Media.Brush)pal.AccentBg:pal.SwitchOff,
            VerticalAlignment=VerticalAlignment.Center,
            Child=knob
        };
        var dock=new DockPanel();
        DockPanel.SetDock(track,Dock.Right);
        dock.Children.Add(track);
        dock.Children.Add(new TextBlock{
            Text=label,
            FontFamily=uiFont,
            FontSize=12.2,
            FontWeight=FontWeights.Medium,
            Foreground=pal.Ink,
            VerticalAlignment=VerticalAlignment.Center
        });
        var row=new Border{
            CornerRadius=new CornerRadius(9),
            Padding=new Thickness(6,4.5,6,4.5),
            Background=Brushes.Transparent,
            Cursor=Cursors.Hand,
            Child=dock
        };
        row.MouseEnter+=delegate{row.Background=pal.TileHover;};
        row.MouseLeave+=delegate{row.Background=Brushes.Transparent;};
        row.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){
            e.Handled=true;
            state=!state;
            track.Background=state?(System.Windows.Media.Brush)pal.AccentBg:pal.SwitchOff;
            knob.HorizontalAlignment=state?HorizontalAlignment.Right:HorizontalAlignment.Left;
            onChange(state);
        };
        return row;
    }

    static void ApplySlimScrollBar(ScrollViewer sv,string hex){
        string xaml=
            "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>"
            +"<Setter Property='Width' Value='6'/>"
            +"<Setter Property='MinWidth' Value='6'/>"
            +"<Setter Property='Margin' Value='2,2,1,2'/>"
            +"<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>"
            +"<Grid Background='Transparent'>"
            +"<Track Name='PART_Track' IsDirectionReversed='True'>"
            +"<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>"
            +"<Border CornerRadius='3' Background='"+hex+"' Opacity='0.65'/>"
            +"</ControlTemplate></Thumb.Template></Thumb></Track.Thumb>"
            +"</Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";
        sv.Resources[typeof(ScrollBar)]=(Style)System.Windows.Markup.XamlReader.Parse(xaml);
    }

    static Border MakeFooterBtn(string label,string tip,MenuPalette pal,bool danger,Action onClick){
        var tb=new TextBlock{
            Text=label,
            FontFamily=uiFont,
            FontSize=11.5,
            FontWeight=FontWeights.Medium,
            Foreground=danger?pal.DangerInk:pal.Muted,
            HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center
        };
        var b=new Border{
            CornerRadius=new CornerRadius(8),
            Padding=new Thickness(3,5,3,5),
            Margin=new Thickness(1.5,0,1.5,0),
            Background=Brushes.Transparent,
            Cursor=Cursors.Hand,
            ToolTip=tip,
            Child=tb
        };
        b.MouseEnter+=delegate{
            b.Background=danger?pal.DangerHover:pal.TileHover;
            if(!danger)tb.Foreground=pal.Ink;
        };
        b.MouseLeave+=delegate{
            b.Background=Brushes.Transparent;
            tb.Foreground=danger?pal.DangerInk:pal.Muted;
        };
        b.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){e.Handled=true;onClick();};
        return b;
    }
}
