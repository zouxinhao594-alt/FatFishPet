using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Pet {
    static string ProjectHome(){
        string current=System.IO.Path.GetDirectoryName(typeof(Pet).Assembly.Location);
        string link=System.IO.Path.Combine(current,"project.path");
        string project=File.Exists(link)?File.ReadAllText(link).Trim():current;
        if(!File.Exists(System.IO.Path.Combine(project,"README.md")))throw new FileNotFoundException("没有找到源码目录中的接手说明。");
        return project;
    }
    static Button HandButton(string text,Action click){
        var b=new Button{Content=text,Padding=new Thickness(9,5,9,5),Margin=new Thickness(0,2,8,3),MinHeight=30};
        b.Click+=delegate{try{click();}catch(Exception ex){MessageBox.Show(ex.Message,"大肥鱼桌宠");}};
        return b;
    }
    static Window MakeHandoff(string project){
        var w=new Window{Title="大肥鱼 · 反重力接手",Width=544,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterScreen,ResizeMode=ResizeMode.NoResize,FontFamily=uiFont,Background=Brush("#FFF9F3")};
        var box=new StackPanel{Margin=new Thickness(22)};
        box.Children.Add(new TextBlock{Text="从这里继续照顾大肥鱼",FontSize=22,FontWeight=FontWeights.SemiBold,Foreground=Brush("#693C32")});
        box.Children.Add(new TextBlock{Text="首次接手时，在反重力左边点新建项目，选择本机文件夹，把下面的目录粘进去。以后直接打开该项目。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,8)});
        box.Children.Add(new TextBox{Text=project,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(7),FontSize=13});
        var row=new WrapPanel{Margin=new Thickness(0,9,0,0)};box.Children.Add(row);
        string prompt="继续本机的大肥鱼桌宠项目。先读 README.md，再根据我的新要求继续。请保留角色卡、文字回复和点歌功能。";
        row.Children.Add(HandButton("复制目录",()=>Clipboard.SetText(project)));
        row.Children.Add(HandButton("复制续做提示",()=>Clipboard.SetText(prompt)));
        row.Children.Add(HandButton("打开接手说明",()=>Process.Start("notepad.exe","\""+System.IO.Path.Combine(project,"README.md")+"\"")));
        row.Children.Add(HandButton("启动反重力",()=>{
            string app=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Antigravity.lnk");
            if(!File.Exists(app))app=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\antigravity\Antigravity.exe");
            Process.Start(new ProcessStartInfo(app){UseShellExecute=true,WorkingDirectory=project});}));
        box.Children.Add(new TextBlock{Text="这个入口不会自动发消息，也不会复制聊天记录。",Foreground=Brush("#72645F"),Margin=new Thickness(0,7,0,0)});
        w.Content=box;return w;
    }
    static void RunHandoff(){try{new Application().Run(MakeHandoff(ProjectHome()));}catch(Exception e){MessageBox.Show(e.Message,"大肥鱼桌宠");}}
    void OpenProject(){try{var w=MakeHandoff(ProjectHome());w.Owner=this;w.Show();w.Activate();}catch(Exception e){Say(e.Message,6);}}
}