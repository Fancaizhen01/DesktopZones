using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

[assembly:System.Reflection.AssemblyTitle("DesktopZones")]
[assembly:System.Reflection.AssemblyVersion("1.2.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("1.2.0.0")]

static class Native {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p,IntPtr after,string cls,string name);
    [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,int flags);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ScreenToClient(IntPtr h,ref Drawing.Point p);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileInfo {
        public IntPtr icon;public int index;public uint attr;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string display;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string kind;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string file,uint attr,out FileInfo info,uint cb,uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("shell32.dll", CharSet=CharSet.Unicode)] static extern int SHParseDisplayName(string path,IntPtr bind,out IntPtr pidl,uint mask,out uint attr);
    [DllImport("shell32.dll", CharSet=CharSet.Unicode,EntryPoint="SHGetFileInfoW",ExactSpelling=true)] static extern IntPtr SHGetItemIcon(IntPtr pidl,uint attr,out FileInfo info,uint cb,uint flags);
    public static ImageSource Art(string path){
        FileInfo f;
        if(path.StartsWith("shell:")){
            IntPtr pidl; uint attr;
            if(SHParseDisplayName(path,IntPtr.Zero,out pidl,0,out attr)!=0)return null;
            try{if(SHGetItemIcon(pidl,0,out f,(uint)Marshal.SizeOf(typeof(FileInfo)),0x108)==IntPtr.Zero || f.icon==IntPtr.Zero)return null;}
            finally{Marshal.FreeCoTaskMem(pidl);}
        }
        else if(SHGetFileInfo(path,0,out f,(uint)Marshal.SizeOf(typeof(FileInfo)),0x100)==IntPtr.Zero || f.icon==IntPtr.Zero)return null;
        try{var src=Imaging.CreateBitmapSourceFromHIcon(f.icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());src.Freeze();return src;}
        finally{DestroyIcon(f.icon);}
    }
    public static IntPtr List(){
        foreach(string c in new[]{"Progman","WorkerW"}){
            IntPtr p=IntPtr.Zero;
            while((p=FindWindowEx(IntPtr.Zero,p,c,null))!=IntPtr.Zero){
                IntPtr view=FindWindowEx(p,IntPtr.Zero,"SHELLDLL_DefView",null);
                if(view!=IntPtr.Zero)return FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
            }
        }
        return IntPtr.Zero;
    }
}
class Entry {
    public string name,path; public int group,rank;
    public readonly bool plainFolder;
    public Entry(int g,string n,string p,int r=5,bool folder=false){group=g;name=n;path=p;rank=r;plainFolder=folder;}
}
static class FolderArt {
    // Keep the saved system icon style at index 3.
    public static readonly string[] Names={"薄荷青","晴空蓝","雾紫","系统默认","珊瑚粉"};
    public static readonly ImageSource[] Icons={
        Draw("#CBFFF1","#65E5CF","#15ADAB","#116976"),
        Draw("#DBF5FF","#80D0FF","#4089F0","#2856AD"),
        Draw("#F4E6FF","#C8ACFF","#926BE7","#5846A4"),
        null,
        Draw("#FFEAE1","#FFB5A7","#E97182","#A24864")
    };
    static Color C(string s){return (Color)ColorConverter.ConvertFromString(s);}
    static ImageSource Draw(string top,string light,string mid,string deep){
        var art=new DrawingGroup();
        using(var dc=art.Open()){
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,64,64));
            var rim=new Pen(new SolidColorBrush(C("#ABFFFFFF")),1);
            var back=new LinearGradientBrush(C(light),C(deep),82);
            dc.DrawGeometry(back,new Pen(new SolidColorBrush(C("#800B263C")),1),
                Geometry.Parse("M3,15 Q3,9 9,9 H22 C26,9 27,15 31,15 H55 Q61,15 61,21 V48 Q61,55 54,55 H10 Q3,55 3,48 Z"));
            dc.DrawRoundedRectangle(new SolidColorBrush(C(top)),null,new Rect(9,19,46,24),3,3);
            dc.DrawRoundedRectangle(Brushes.White,null,new Rect(7,22,50,23),3,3);
            var front=new LinearGradientBrush{StartPoint=new Point(.28,0),EndPoint=new Point(.64,1)};
            front.GradientStops.Add(new GradientStop(C(top),0));
            front.GradientStops.Add(new GradientStop(C(light),.32));
            front.GradientStops.Add(new GradientStop(C(mid),1));
            var face=Geometry.Parse("M7,29 H27 C31,29 32,24 36,24 H57 Q62,24 61.5,30 L59.5,49 Q59,55 53,55 H11 Q5,55 4.5,49 L2.5,34 Q2,29 7,29 Z");
            dc.DrawGeometry(front,rim,face);
            dc.PushClip(face);
            dc.DrawEllipse(new SolidColorBrush(C("#24FFFFFF")),null,new Point(6,22),43,24);
            dc.Pop();
        }
        var image=new DrawingImage(art);image.Freeze();return image;
    }
}
partial class Zone:UserControl {
    public readonly ScrollViewer scroll=new ScrollViewer();
    public readonly WrapPanel grid=new WrapPanel();
    public IntPtr handle;
    readonly TextBlock title=new TextBlock(),count=new TextBlock(),arrow=new TextBlock();
    string caption;
    readonly int idx;
    readonly Border outer=new Border();
    bool closed;

    static SolidColorBrush ColorOf(string value){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));}
    static MenuItem Menu(string text,Action run){
        var m=new MenuItem{Header=text};m.Click+=delegate{run();};return m;
    }
    public Zone(int i,string text){
        idx=i;folderStyle=new[]{0,1,4,2}[i];caption=text;Title="桌面分区 · "+text;
        Background=Brushes.Transparent;Foreground=Brushes.White;
        FontFamily=new FontFamily("Microsoft YaHei UI");Width=380;Height=330;
        outer.BorderBrush=ColorOf("#54DBF1F0");outer.BorderThickness=new Thickness(1);outer.CornerRadius=new CornerRadius(17);
        var stack=new DockPanel();outer.Child=stack;Content=outer;
        var head=header;head.Height=50;head.CornerRadius=new CornerRadius(16,16,0,0);head.Padding=new Thickness(19,0,18,0);
        var line=new DockPanel();head.Child=line;
        arrow.Text="▴";arrow.FontSize=16;arrow.VerticalAlignment=VerticalAlignment.Center;
        count.FontSize=13;count.Foreground=ColorOf("#D0E1F1F4");count.Margin=new Thickness(0,0,8,0);count.VerticalAlignment=VerticalAlignment.Center;
        title.Text=text;title.FontSize=17;title.FontWeight=FontWeights.SemiBold;title.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(arrow,Dock.Right);line.Children.Add(arrow);AddViewButton(line);DockPanel.SetDock(count,Dock.Right);line.Children.Add(count);line.Children.Add(title);
        DockPanel.SetDock(head,Dock.Top);stack.Children.Add(head);
        scroll.Margin=new Thickness(9,9,5,10);scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;scroll.CanContentScroll=false;scroll.Content=grid;
        scroll.PanningMode=PanningMode.VerticalOnly;stack.Children.Add(scroll);
        var tpl=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollViewer'>
        <Grid><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='10'/></Grid.ColumnDefinitions>
        <ScrollContentPresenter x:Name='PART_ScrollContentPresenter' CanContentScroll='False' Content='{TemplateBinding Content}'/>
        <ScrollBar Grid.Column='1' Width='8' x:Name='PART_VerticalScrollBar' Orientation='Vertical' Maximum='{TemplateBinding ScrollableHeight}' ViewportSize='{TemplateBinding ViewportHeight}' Value='{Binding VerticalOffset,RelativeSource={RelativeSource TemplatedParent},Mode=OneWay}' Visibility='{TemplateBinding ComputedVerticalScrollBarVisibility}'>
        <ScrollBar.Template><ControlTemplate TargetType='ScrollBar'>
        <Border Background='#18FFFFFF' CornerRadius='4' Margin='1,2'>
        <Track x:Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
        <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
        <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
        <Border Background='#9BD6E6F0' CornerRadius='4'/>
        </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
        </Track></Border></ControlTemplate></ScrollBar.Template></ScrollBar></Grid></ControlTemplate>");
        scroll.Template=tpl;
        PreviewMouseWheel+=delegate(object o,MouseWheelEventArgs e){if(!FoldedView){scroll.ScrollToVerticalOffset(scroll.VerticalOffset-e.Delta/120.0*104);e.Handled=true;}};
        var menu=new ContextMenu();
        AddNewMenu(menu,true);
        var blank=new ContextMenu();
        AddNewMenu(blank,true);
        blank.Items.Add(Menu("刷新桌面文件",delegate{Zones.Load(true);}));
        outer.ContextMenu=blank;
        grid.Background=Brushes.Transparent;scroll.Background=Brushes.Transparent;
        ViewMenu(menu);
        Options(menu);
        menu.Items.Add(Menu("配置功能…",Zones.Configure));
        menu.Items.Add(Menu("刷新桌面文件",delegate {Zones.Load(true);}));
        menu.Items.Add(Menu("打开原桌面文件夹",delegate{Zones.Open(Zones.desk);}));
        menu.Items.Add(new Separator());
        menu.Items.Add(Menu("退出并恢复桌面图标",Zones.Disable));head.ContextMenu=menu;
    }
    HwndSource hostWindow;
    public string Title;
    public void Attach(){
        var p=new HwndSourceParameters(Title);
        p.ParentWindow=Zones.host;
        p.WindowStyle=0x56000000;
        p.ExtendedWindowStyle=0x08000000;
        p.UsesPerPixelTransparency=true;
        p.SetPosition(-20000,-20000);p.SetSize(600,540);
        hostWindow=new HwndSource(p);
        hostWindow.CompositionTarget.BackgroundColor=Colors.Transparent;
        hostWindow.RootVisual=this;
        handle=hostWindow.Handle;
        if(Native.GetParent(handle)!=Zones.host)throw new Exception("Cannot attach "+caption);
        ArrangeZone();
    }
    public void Fold(bool value){
        if(IsFocusedView)RestoreView();
        closed=value;ArrangeZone();Zones.Save();
    }
    static void AnimateHover(Animatable target,DependencyProperty property,double value,int ms,Action finished=null){
        // Start at the displayed value so rapid changes of direction stay smooth.
        double from=(double)target.GetValue(property);
        target.BeginAnimation(property,null);
        target.SetValue(property,value);
        if(!SystemParameters.ClientAreaAnimation || from==value){
            if(finished!=null)finished();
            return;
        }
        var motion=new DoubleAnimation(from,value,TimeSpan.FromMilliseconds(ms)){
            EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},
            FillBehavior=FillBehavior.Stop
        };
        if(finished!=null)motion.Completed+=delegate{finished();};
        target.BeginAnimation(property,motion);
    }
    static void Highlight(Border tile,Image icon,bool over){
        if(over && active!=null)return;
        var scale=icon.RenderTransform as ScaleTransform;
        if(scale==null){
            if(!over)return;
            icon.RenderTransformOrigin=new Point(.5,.5);
            icon.RenderTransform=scale=new ScaleTransform();
            tile.Background=new SolidColorBrush(Color.FromRgb(222,244,255)){Opacity=0};
        }
        var glow=icon.Effect as DropShadowEffect;
        if(glow==null){
            if(!over)return;
            icon.Effect=glow=new DropShadowEffect{Color=Colors.White,BlurRadius=9,ShadowDepth=0,Opacity=0};
        }
        int ms=over?130:160;
        double zoom=over?1.10:1;
        AnimateHover(scale,ScaleTransform.ScaleXProperty,zoom,ms);
        AnimateHover(scale,ScaleTransform.ScaleYProperty,zoom,ms);
        AnimateHover(tile.Background,Brush.OpacityProperty,over?.21:0,ms);
        AnimateHover(glow,DropShadowEffect.OpacityProperty,over?.55:0,ms,delegate{
            if(!over && icon.Effect==glow && glow.Opacity==0)icon.Effect=null;
        });
    }
    public void Fill(IEnumerable<Entry> files) {
        double old=scroll.VerticalOffset;
        grid.Children.Clear();
        foreach(var file in files){
            var f=file;
            var box=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            var image=new Image{Height=41,Width=41,Stretch=Stretch.Uniform};
            box.Children.Add(image);
            if(Prefs.Current.Color && f.plainFolder && FolderArt.Icons[folderStyle]!=null)image.Source=FolderArt.Icons[folderStyle];
            else Zones.LoadIcon(f.path,image);
            var label=new TextBlock{Text=f.name,FontSize=13.5,TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.Wrap,LineHeight=18,Height=37,Foreground=Brushes.White,Margin=new Thickness(1,6,1,0)};
            label.Effect=Ink;box.Children.Add(label);
            var tile=new Border{Background=Brushes.Transparent,Height=104,Width=TileWidth(),CornerRadius=new CornerRadius(9),Padding=new Thickness(5,4,5,2),Child=box,ToolTip=f.path.StartsWith("shell:")?f.name:f.path,Cursor=Cursors.Hand};
            tile.Tag=f;
            ToolTipService.SetInitialShowDelay(tile,350);
            tile.MouseEnter+=delegate{if(Prefs.Current.Hover)Highlight(tile,image,true);else tile.Background=ColorOf("#28FFFFFF");};
            tile.MouseLeave+=delegate{if(Prefs.Current.Hover)Highlight(tile,image,false);else tile.Background=Brushes.Transparent;};
            tile.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){Begin(MoveIcon,e,f,tile);};
            tile.ContextMenu=new ContextMenu();
            tile.ContextMenuOpening+=delegate{
                if(tile.ContextMenu.Items.Count==0)BuildMenu(tile.ContextMenu,f);
            };
            grid.Children.Add(tile);
        }
        PlaceSpaces();UpdateCount();
        scroll.ScrollToVerticalOffset(old);
    }
    void BuildMenu(ContextMenu m,Entry f){
            m.Items.Add(Menu("打开",delegate{Zones.Open(f.path);}));
            if(!f.path.StartsWith("shell:")){
                m.Items.Add(Menu("打开文件所在位置",delegate{Process.Start("explorer.exe","/select,\""+f.path+"\"");}));
                m.Items.Add(Menu("复制原路径",delegate{try{Clipboard.SetText(f.path);}catch{}}));
            }
            AddNewMenu(m,false);
            var choose=new MenuItem{Header="显示在分区"};
            for(int j=0;j<4;j++){
                int g=j;
                var option=Menu(Zones.Labels[g].Replace("_","__"),delegate{Zones.Assign(f,g);});
                choose.SubmenuOpened+=delegate{option.Header=Zones.Labels[g].Replace("_","__");};
                option.IsChecked=g==idx;choose.Items.Add(option);
            }
            choose.Items.Add(new Separator());
            choose.Items.Add(Menu("恢复自动分类",delegate{Zones.Assign(f,-1);}));
            m.Items.Add(choose);
            if(Prefs.Current.Recycle && ZoneRecycle.CanOffer(f.path)){
                m.Items.Add(new Separator());
                m.Items.Add(Menu("删除到回收站…",delegate{ZoneRecycle.Confirm(f.path);}));
            }
    }
}
partial class Zones {
    public static readonly string desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    static readonly string common=Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
    static readonly string dir=Prefs.Data;
    static readonly List<Zone> windows=new List<Zone>();
    static readonly Dictionary<string,ImageSource> cache=new Dictionary<string,ImageSource>();
    static readonly DispatcherTimer refresh=new DispatcherTimer();
    static readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
    static Forms.NotifyIcon indicator;
    static volatile bool dirty;
    static bool didHide,ending;

    public static void Disable(){Quit();}
    static IntPtr list;
    public static IntPtr host;
    static EventWaitHandle stop,check;
    static string screen;
    static readonly System.Collections.Concurrent.BlockingCollection<Action> iconWork=new System.Collections.Concurrent.BlockingCollection<Action>();
    static readonly string artDir=Path.Combine(dir,"IconCache");
    static int reusedIcons;
    static void StartIcons(){
        var worker=new Thread(delegate(){
            foreach(var job in iconWork.GetConsumingEnumerable())try{job();}catch(Exception){/* A missing icon must not block other entries. */}
        });
        worker.IsBackground=true;worker.SetApartmentState(ApartmentState.STA);worker.Start();
    }
    internal static void LoadIcon(string path,Image target){
        ImageSource value;
        if(cache.TryGetValue(path,out value)){target.Source=value;return;}
        string file;
        using(var sha=System.Security.Cryptography.SHA256.Create()){
            file=Path.Combine(artDir,BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(path))).Replace("-","")+".png");
        }
        try{
            if(File.Exists(file))using(var stream=File.OpenRead(file)){
                var saved=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                saved.Freeze();target.Source=saved;reusedIcons++;
            }
        }catch(Exception){}
        iconWork.Add(delegate{
            var icon=Native.Art(path) as BitmapSource;
            if(icon==null)return;
            icon.Freeze();
            target.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                cache[path]=icon;target.Source=icon;
            }));
            Directory.CreateDirectory(artDir);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(icon));
            using(var ms=new MemoryStream()){
                png.Save(ms);var content=ms.ToArray();
                if(!File.Exists(file)||!File.ReadAllBytes(file).SequenceEqual(content))File.WriteAllBytes(file,content);
            }
        });
    }
    public static void Open(string path) {
        try{
            if(path.StartsWith("shell:"))Process.Start("explorer.exe",path);
            else Process.Start(new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(path)});
        }catch(Exception e){MessageBox.Show(e.Message,"无法打开原位置");}
    }
    static int Category(FileSystemInfo f){
        if(f is DirectoryInfo)return 0;
        switch(f.Extension.ToLowerInvariant()){
            case ".lnk":case ".url":case ".exe":case ".bat":case ".cmd":case ".msc":case ".appref-ms":return 3;
            case ".pdf":case ".doc":case ".docx":case ".ppt":case ".pptx":case ".xlsx":case ".xls":case ".md":case ".html":return 1;
            case ".v":case ".sv":case ".xpr":case ".py":case ".cpp":case ".c":case ".sln":return 0;
            default:return 2;
        }
    }
    public static void Load(bool manual){
        dirty=false;
        if(manual)cache.Clear();
        var all=new List<Entry>();
        foreach(string root in new[]{desk,common}.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        foreach(var f in new DirectoryInfo(root).EnumerateFileSystemInfos()){
            if((f.Attributes&(FileAttributes.Hidden|FileAttributes.System))!=0)continue;
            string name=(f.Extension.ToLowerInvariant()==".lnk"||f.Extension.ToLowerInvariant()==".url")?Path.GetFileNameWithoutExtension(f.Name):f.Name;
            // Preserve shell overrides and links, even when the entry is manually sorted.
            bool plain=f is DirectoryInfo && (f.Attributes&(FileAttributes.ReadOnly|FileAttributes.ReparsePoint))==0
                && !File.Exists(Path.Combine(f.FullName,"desktop.ini"));
            all.Add(new Entry(Category(f),name,f.FullName,f is DirectoryInfo?3:5,plain));
        }
        if(Prefs.Current.Panels && Prefs.Current.SystemLinks){
            all.Add(new Entry(3,"此电脑","shell:MyComputerFolder",0));
            all.Add(new Entry(2,"回收站","shell:RecycleBinFolder",0));
            all.Add(new Entry(3,"控制面板","shell:ControlPanelFolder",8));
            all.Add(new Entry(3,"个人文件夹",Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),8));
        }
        if(Prefs.Current.Panels && Prefs.Current.Steam){
            foreach(var folder in all.Where(f=>f.plainFolder).ToArray()){
                try{
                    foreach(string url in Directory.EnumerateFiles(folder.path,"*.url")){
                        var info=new FileInfo(url);
                        if(info.Length>32768 || (info.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint))!=0)continue;
                        if(File.ReadLines(url).Any(line=>line.Trim().StartsWith("URL=steam://rungameid/",StringComparison.OrdinalIgnoreCase)))
                            all.Add(new Entry(3,Path.GetFileNameWithoutExtension(url),url,1));
                    }
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        RouteEntries(all);
        if(cache.Count>all.Count+60)cache.Clear();
    }
    static void Watch(string folder) {
        if(!Directory.Exists(folder))return;
        var w=new FileSystemWatcher(folder){NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.Attributes};
        w.Renamed+=delegate{dirty=true;};w.Created+=delegate{dirty=true;};w.Deleted+=delegate{dirty=true;};w.Changed+=delegate{dirty=true;};w.Error+=delegate{dirty=true;};
        w.EnableRaisingEvents=true;watchers.Add(w);
    }
    static void Restore(){
        Integrations.Restore();
        if(didHide && list!=IntPtr.Zero && Native.List()==list)Native.ShowWindowAsync(list,8);
        didHide=false;
    }
    public static void Quit(){
        if(ending)return;
        ending=true;refresh.Stop();Restore();
        if(searchBar!=null)searchBar.Dispose();
        if(indicator!=null){indicator.Visible=false;indicator.Dispose();}
        foreach(var w in watchers)w.Dispose();
        Application.Current.Shutdown();
    }
    static void Inspect(){
        var lines=new List<string>();
        foreach(var z in windows){
            z.UpdateLayout();
            var s=z.scroll;
            int themed=z.grid.Children.OfType<Border>().Count(b=>b.Tag is Entry && ((Image)((StackPanel)b.Child).Children[0]).Source is DrawingImage);
            lines.Add(z.Title+" | items="+z.Entries().Count+" | scroll="+s.VerticalOffset+"/"+s.ScrollableHeight+" | width="+s.ViewportWidth+" | viewport="+s.ViewportHeight+" | visible="+Native.IsWindowVisible(z.handle)+" | parent="+Native.GetParent(z.handle)+" | handle="+z.handle+" | themed="+themed+" | color="+z.FolderColor+" | focus="+z.IsFocusedView+" | inbox="+(Inbox==z.Number)+" | gaps="+Spaces[z.Number].Count);
        }
        File.WriteAllLines(Path.Combine(dir,"state.txt"),lines);
    }
    static void Run(){
        list=Native.List();
        host=list==IntPtr.Zero?IntPtr.Zero:Native.GetParent(list);
        if(host==IntPtr.Zero || !Native.IsWindowVisible(host) || !Directory.Exists(desk)){
            var retry=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
            retry.Tick+=delegate{retry.Stop();if(stop.WaitOne(0))Quit();else Run();};
            retry.Start();return;
        }
        var prefs=Prefs.Current;
        if(prefs.Panels){
            ReadLayout();
            foreach(string name in labels){
                var z=new Zone(windows.Count,name);
                if(layout!=null)z.RestoreBox(layout.Elements("zone").FirstOrDefault(n=>(int)n.Attribute("id")==windows.Count));
                windows.Add(z);z.Attach();
            }
            StartIcons();
        }
        if(prefs.Panels || prefs.Search){
            Watch(desk);Watch(common);Load(true);
        }
        if(prefs.Search)AddSearch();
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("配置功能…",null,delegate{Configure();});
        if(prefs.Panels || prefs.Search)menu.Items.Add("刷新桌面文件",null,delegate{Load(true);});
        if(prefs.Panels){
            menu.Items.Add("全部展开",null,delegate{foreach(var z in windows)z.Fold(false);});
            menu.Items.Add("全部收起",null,delegate{foreach(var z in windows)z.Fold(true);});
            menu.Items.Add("恢复四区默认位置和大小",null,delegate{ResetBoxes();});
        }
        menu.Items.Add("打开原桌面文件夹",null,delegate{Open(desk);});
        menu.Items.Add("退出并恢复桌面图标",null,delegate{Disable();});
        indicator=new Forms.NotifyIcon{Text="桌面分区 · 右键管理",Icon=Drawing.SystemIcons.Application,ContextMenuStrip=menu,Visible=true};
        Integrations.Apply(prefs,indicator);
        HideOriginalsWhenReady();
        DateTime settlingUntil=DateTime.UtcNow.AddSeconds(20);
        screen=Forms.Screen.PrimaryScreen.WorkingArea.ToString();
        refresh.Interval=TimeSpan.FromMilliseconds(750);
        refresh.Tick+=delegate{
            if(stop.WaitOne(0)){Quit();return;}
            if(Native.List()!=list || windows.Any(z=>Native.GetParent(z.handle)!=host)){reattach=true;Quit();return;}
            if(DateTime.UtcNow<settlingUntil)HideOriginalsWhenReady();
            if(dirty && Zone.active==null)try{Load(false);}catch(IOException){dirty=true;}
            string current=Forms.Screen.PrimaryScreen.WorkingArea.ToString();
            if(current!=screen && Zone.active==null){
                screen=current;
                foreach(var z in windows){
                    if(layout!=null)z.RestoreBox(layout.Elements("zone").FirstOrDefault(n=>(int)n.Attribute("id")==z.Number));
                    z.ArrangeZone();
                }
                if(searchBar!=null)searchBar.Place();
            }
            if(check.WaitOne(0))Inspect();
            if(requestSettings.WaitOne(0))Configure();
        };
        refresh.Start();check.Set();
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(delegate{
            try{File.WriteAllText(Path.Combine(dir,"startup.txt"),"ReadyMs="+(long)(DateTime.Now-Process.GetCurrentProcess().StartTime).TotalMilliseconds+" IconsFromCache="+reusedIcons);}catch(IOException){}
        }));
    }
    static void HideOriginalsWhenReady(){
        if(windows.Count==4 && Native.IsWindowVisible(list) && windows.All(w=>Native.IsWindowVisible(w.handle) && Native.GetParent(w.handle)==host)){
            didHide=true;Native.ShowWindowAsync(list,0);
        }
    }
    static bool OtherDesktopRunning(){
        using(var self=Process.GetCurrentProcess()){
            foreach(var p in Process.GetProcessesByName("DesktopZones")){
                using(p)if(p.Id!=self.Id && p.SessionId==self.SessionId){
                    try{if(!p.WaitForExit(800))return true;}catch(InvalidOperationException){}
                }
            }
        }
        return false;
    }
    static bool reattach;
    static EventWaitHandle requestSettings;
    static SettingsView dialog;
    public static void Configure(){
        if(dialog!=null){dialog.Activate();return;}
        dialog=new SettingsView(Prefs.Current);
        try{
            if(dialog.ShowDialog()==true){
                reattach=true;
                Quit();
            }
        }finally{dialog=null;}
    }
    [STAThread] static void Main(string[] args){
        const string name=@"Local\DesktopZones.Public.v1";
        bool login=args.Contains("--login");
        if(login && !File.Exists(Prefs.FileName))return;
        if(args.Contains("--stop")||args.Contains("--check")){
            try{using(var ev=EventWaitHandle.OpenExisting(name+(args.Contains("--stop")?"_stop":"_check")))ev.Set();}
            catch(WaitHandleCannotBeOpenedException){}
            return;
        }
        bool own;
        using(var mutex=new Mutex(true,name,out own)){
            if(!own){
                if(!login)try{using(var ev=EventWaitHandle.OpenExisting(name+"_settings"))ev.Set();}catch(WaitHandleCannotBeOpenedException){}
                return;
            }
            stop=new EventWaitHandle(false,EventResetMode.AutoReset,name+"_stop");
            check=new EventWaitHandle(false,EventResetMode.AutoReset,name+"_check");
            requestSettings=new EventWaitHandle(false,EventResetMode.AutoReset,name+"_settings");
            var a=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            bool signingOut=false;
            a.SessionEnding+=delegate{signingOut=true;reattach=false;};
            a.Exit+=delegate{Restore();};
            a.DispatcherUnhandledException+=delegate(object o,DispatcherUnhandledExceptionEventArgs e){
                e.Handled=true;Restore();File.WriteAllText(Path.Combine(dir,"error.txt"),e.Exception.ToString());Quit();
            };
            a.Startup+=delegate{
                try{
                    Prefs.Current=Prefs.Read(Prefs.FileName);
                    if(!File.Exists(Prefs.FileName)||args.Contains("--settings")){
                        var first=new SettingsView(Prefs.Current);
                        if(first.ShowDialog()!=true){a.Shutdown();return;}
                        Prefs.Current=Prefs.Read(Prefs.FileName);
                    }

                    if(OtherDesktopRunning()){
                        if(!login)MessageBox.Show("请先退出另一个桌面分区程序，避免两份分区重叠。","DesktopZones");
                        a.Shutdown();return;
                    }
                    Run();
                }catch(Exception ex){Restore();MessageBox.Show(ex.Message,"DesktopZones");a.Shutdown(1);}
            };
            try{a.Run();}finally{Restore();}
            if(signingOut)return;
        }
        // A fresh Explorer desktop has a new parent HWND. Release our mutex first.
        if(reattach && !Environment.HasShutdownStarted)
            Process.Start(Forms.Application.ExecutablePath,"--login");
    }
}
