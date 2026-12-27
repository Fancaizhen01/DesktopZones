using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

sealed class SettingsView : Window {
    internal readonly CheckBox panels,colors,hover,drag,links,steam,trash,search,apps,index,login,hide,bar,wall;
    readonly Button browse;
    string player;
    static Brush Ink(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
    static TextBlock Text(string title,double size,string color){
        return new TextBlock{Text=title,FontSize=size,Foreground=Ink(color),TextWrapping=TextWrapping.Wrap};
    }
    static StackPanel Card(Panel parent,string title){
        var items=new StackPanel();
        var caption=Text(title,15,"#08736C");
        caption.FontWeight=FontWeights.SemiBold;
        items.Children.Add(caption);
        parent.Children.Add(new Border{CornerRadius=new CornerRadius(12),Padding=new Thickness(17,14,17,16),
            Margin=new Thickness(5),Background=Brushes.White,Child=items});
        return items;
    }
    static CheckBox Option(Panel panel,string label,bool value){
        var box=new CheckBox{Content=label,IsChecked=value,VerticalContentAlignment=VerticalAlignment.Center,
            Margin=new Thickness(0,10,0,0),MinHeight=21,Foreground=Ink("#163643")};
        panel.Children.Add(box);
        return box;
    }
    static Button ActionButton(string text){
        return new Button{Content=text,MinHeight=34,MinWidth=86,Margin=new Thickness(5,0,0,0),
            Background=Brushes.White,BorderBrush=Ink("#C2D6D6"),Padding=new Thickness(10,3,10,3)};
    }
    internal SettingsView(Prefs prefs){
        Title="DesktopZones · 配置功能";
        FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=13;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Width=Math.Min(760,SystemParameters.WorkArea.Width);
        Height=Math.Min(598,SystemParameters.WorkArea.Height);
        ResizeMode=ResizeMode.CanMinimize;
        Background=Ink("#EFF5F5");
        var root=new DockPanel{Margin=new Thickness(18,16,18,14)};
        Content=new Border{Background=Background,Child=root};
        var head=new StackPanel{Margin=new Thickness(7,0,7,10)};
        DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
        var heading=Text("选择桌面功能",23,"#14333D");
        heading.FontWeight=FontWeights.SemiBold;head.Children.Add(heading);
        head.Children.Add(Text("勾选需要的功能，应用后可从托盘重新配置。拖动图标只会调整排列。",13,"#45626B"));
        var bottom=new DockPanel{Margin=new Thickness(6,10,6,0)};
        DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        var apply=ActionButton("保存并应用");apply.Background=Ink("#0C7169");apply.Foreground=Brushes.White;
        var cancel=ActionButton("取消");cancel.IsCancel=true;
        DockPanel.SetDock(apply,Dock.Right);bottom.Children.Add(apply);
        DockPanel.SetDock(cancel,Dock.Right);bottom.Children.Add(cancel);
        var tip=Text("设置仅对当前 Windows 账户生效",12,"#516973");tip.VerticalAlignment=VerticalAlignment.Center;
        bottom.Children.Add(tip);
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var left=new StackPanel();var right=new StackPanel();
        grid.Children.Add(left);grid.Children.Add(right);Grid.SetColumn(right,1);
        root.Children.Add(new ScrollViewer{Content=grid,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var layout=Card(left,"桌面分区");
        panels=Option(layout,"启用四个可滚动分区",prefs.Panels);
        colors=Option(layout,"使用分区配色的文件夹图标",prefs.Color);
        hover=Option(layout,"鼠标悬停时放大并提亮图标",prefs.Hover);
        drag=Option(layout,"允许拖动排序和跨区移动",prefs.Drag);
        links=Option(layout,"添加此电脑、回收站等系统入口",prefs.SystemLinks);
        steam=Option(layout,"在桌面一级子目录查找 Steam 入口",prefs.Steam);
        trash=Option(layout,"右键菜单允许移入回收站",prefs.Recycle);
        var warning=Text("删除会影响真实文件或文件夹，操作前会再次确认。关闭分区则保留 Windows 原生图标。",12,"#785640");
        warning.Margin=new Thickness(0,10,0,0);layout.Children.Add(warning);
        var boot=Card(left,"登录");
        login=Option(boot,"登录 Windows 后启动 DesktopZones",prefs.Login);
        var find=Card(right,"顶部搜索");
        search=Option(find,"在桌面顶部显示透明搜索框",prefs.Search);
        apps=Option(find,"包含已安装的应用",prefs.Apps);
        index=Option(find,"查询 Windows 本地文件索引",prefs.Index);
        var external=Card(right,"任务栏与动态壁纸");
        hide=Option(external,"运行时自动隐藏任务栏",prefs.AutoHide);
        bar=Option(external,"启动已安装的 TranslucentTB",prefs.TransparentBar);
        wall=Option(external,"启动已安装的 Wallpaper Engine",prefs.Wallpaper);
        player=prefs.WallpaperPath;
        browse=ActionButton("选择壁纸程序…");browse.Margin=new Thickness(0,10,0,0);
        external.Children.Add(browse);
        var note=Text("第三方软件沿用各自的设置，不会自动下载。取消勾选后不再联动启动，已打开的程序会继续运行。",12,"#516973");
        note.Margin=new Thickness(0,10,0,0);external.Children.Add(note);
        browse.Click+=delegate{
            var pick=new OpenFileDialog{Filter="Wallpaper Engine|wallpaper32.exe;wallpaper64.exe",CheckFileExists=true};
            if(pick.ShowDialog(this)==true){player=pick.FileName;UpdateUI();}
        };
        foreach(var cb in new[]{panels,search,wall}){
            cb.Checked+=delegate{UpdateUI();};cb.Unchecked+=delegate{UpdateUI();};
        }
        UpdateUI();
        apply.Click+=delegate{
            try{Selection().Commit();DialogResult=true;}
            catch(Exception e){MessageBox.Show(this,e.Message,"无法保存设置");}
        };
    }
    void UpdateUI(){
        foreach(var cb in new[]{colors,drag,hover,trash,links,steam})cb.IsEnabled=panels.IsChecked==true;
        apps.IsEnabled=index.IsEnabled=search.IsChecked==true;
        browse.IsEnabled=wall.IsChecked==true;
        browse.Content=String.IsNullOrEmpty(player)?"选择壁纸程序…":"已选 "+System.IO.Path.GetFileName(player)+" · 更换";
        browse.ToolTip=player;
    }
    internal Prefs Selection(){
        return new Prefs{
            Panels=panels.IsChecked==true,Color=colors.IsChecked==true,Hover=hover.IsChecked==true,
            Drag=drag.IsChecked==true,Recycle=trash.IsChecked==true,SystemLinks=links.IsChecked==true,
            Steam=steam.IsChecked==true,Search=search.IsChecked==true,Apps=apps.IsChecked==true,
            Index=index.IsChecked==true,Login=login.IsChecked==true,AutoHide=hide.IsChecked==true,
            TransparentBar=bar.IsChecked==true,Wallpaper=wall.IsChecked==true,WallpaperPath=player
        };
    }
}
