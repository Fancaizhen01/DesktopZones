using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

partial class Zones {
    static SkySearch searchBar;
    static void AddSearch(){
        try{
            searchBar=new SkySearch(delegate{return found;});
            searchBar.Attach();
        }catch(Exception ex){SearchFault(ex);}
    }
    internal static void SearchFault(Exception ex){
        try{File.WriteAllText(Path.Combine(dir,"search-error.txt"),ex.GetType().Name+": "+ex.Message);}catch(IOException){}
    }
}
sealed class SkySearch {
    readonly Func<List<Entry>> files;
    readonly List<Entry> apps=new List<Entry>();
    readonly DispatcherTimer debounce=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(210)};
    readonly SemaphoreSlim indexLock=new SemaphoreSlim(1,1);
    readonly Grid idle=new Grid();
    HwndSource host;
    Window popup;
    TextBox input;
    TextBlock prompt;
    StackPanel list;
    Border pane;
    int selected;
    volatile int version;
    readonly List<Entry> matches=new List<Entry>();
    double left,top,width;
    const double Height=51;
    static Brush BrushOf(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    static TextBlock Text(string s,double size,Brush brush){
        return new TextBlock{Text=s,Foreground=brush,FontSize=size,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static DropShadowEffect Ink(){
        return new DropShadowEffect{Color=Color.FromRgb(19,32,49),ShadowDepth=1,Opacity=.95,BlurRadius=4,Direction=270};
    }
    public SkySearch(Func<List<Entry>> desktop){
        files=desktop;
        debounce.Tick+=delegate{debounce.Stop();Lookup(input.Text.Trim(),version);};
        if(!Prefs.Current.Apps)return;
        // The Windows application folder includes both Store and classic programs.
        var worker=new Thread(delegate(){
            try{
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic folder=shell.NameSpace("shell:AppsFolder");
                var data=new List<Entry>();
                foreach(dynamic app in folder.Items()){
                    try{
                        string name=app.Name,id=app.Path;
                        if(!String.IsNullOrWhiteSpace(name)&&!String.IsNullOrWhiteSpace(id)&&!id.Contains("\""))
                            data.Add(new Entry(1,name,"shell:AppsFolder\\"+id));
                    }catch(System.Runtime.InteropServices.COMException){}
                }
                idle.Dispatcher.BeginInvoke(new Action(delegate{
                    apps.AddRange(data);
                    if(popup!=null&&popup.IsVisible)Changed();
                }));
            }catch(Exception ex){Zones.SearchFault(ex);}
        });
        worker.SetApartmentState(ApartmentState.STA);worker.IsBackground=true;worker.Start();
    }
    public void Attach(){
        idle.Children.Add(Field(false));
        var spec=new HwndSourceParameters("桌面搜索"){
            ParentWindow=Zones.host,WindowStyle=0x56000000,ExtendedWindowStyle=0x08000000,UsesPerPixelTransparency=true
        };
        spec.SetSize(700,78);spec.SetPosition(-20000,-20000);
        host=new HwndSource(spec);
        host.CompositionTarget.BackgroundColor=Colors.Transparent;host.RootVisual=idle;
        Place();
    }
    public void Place(){
        if(host==null)return;
        if(popup!=null&&popup.IsVisible)popup.Hide();
        var work=Forms.Screen.PrimaryScreen.WorkingArea;
        double scale=Native.GetDpiForWindow(Zones.host)/96.0;
        int w=(int)Math.Round(Math.Min(540*scale,work.Width*.32));
        int h=(int)Math.Round(Height*scale);
        var pt=new System.Drawing.Point(work.Left+(work.Width-w)/2,work.Top+(int)Math.Round(Math.Min(39*scale,work.Height*.04),MidpointRounding.AwayFromZero));
        left=pt.X/scale;top=pt.Y/scale;idle.Width=width=w/scale;idle.Height=h/scale;
        Native.ScreenToClient(Zones.host,ref pt);
        Native.SetWindowPos(host.Handle,IntPtr.Zero,pt.X,pt.Y,w,h,0x50);
    }
    Border Field(bool editing){
        var background=new Border{Height=Height,CornerRadius=new CornerRadius(Height/2),
            Background=BrushOf(editing?"#87334559":"#592D3D52"),BorderBrush=BrushOf("#9DFFFFFF"),
            BorderThickness=new Thickness(1),Padding=new Thickness(19,0,12,0),Cursor=Cursors.IBeam};
        var row=new DockPanel();background.Child=row;
        var glass=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 17,9 A 8,8 0 1 1 1,9 A 8,8 0 1 1 17,9 M 15,15 L 21,21"),
            Stroke=Brushes.White,StrokeThickness=2,StrokeEndLineCap=PenLineCap.Round,Width=23,Height=23,
            Margin=new Thickness(0,0,13,0),VerticalAlignment=VerticalAlignment.Center,Effect=Ink()};
        DockPanel.SetDock(glass,Dock.Left);row.Children.Add(glass);
        var key=new Border{CornerRadius=new CornerRadius(11),Background=BrushOf("#25FFFFFF"),
            BorderBrush=BrushOf("#65FFFFFF"),BorderThickness=new Thickness(1),Height=28,
            Padding=new Thickness(11,0,11,0),Margin=new Thickness(8,0,0,0),Cursor=Cursors.Hand,
            ToolTip=editing?"清空并收起":"打开 Windows 系统搜索"};
        var hint=Text(editing?"Esc":"Win + S",12.5,Brushes.White);hint.Effect=Ink();key.Child=hint;
        DockPanel.SetDock(key,Dock.Right);row.Children.Add(key);
        key.MouseLeftButtonDown+=delegate(object o,MouseButtonEventArgs e){
            e.Handled=true;
            if(editing)Dismiss();else LaunchSystem();
        };
        var area=new Grid();row.Children.Add(area);
        var label=Text("搜索应用、文件和文件夹",16,Brushes.White);
        label.Effect=Ink();label.IsHitTestVisible=false;area.Children.Add(label);
        if(!editing){
            background.MouseLeftButtonDown+=delegate(object o,MouseButtonEventArgs e){e.Handled=true;Show();};
        }else{
            prompt=label;
            input=new TextBox{FontSize=16,Background=Brushes.Transparent,BorderThickness=new Thickness(0),
                Foreground=Brushes.White,CaretBrush=Brushes.White,VerticalContentAlignment=VerticalAlignment.Center,
                Padding=new Thickness(0),MaxLength=120,IsUndoEnabled=false,Effect=Ink()};
            AutomationProperties.SetName(input,"桌面搜索输入框");
            input.TextChanged+=delegate{Changed();};area.Children.Add(input);
            background.MouseLeftButtonDown+=delegate{input.Focus();};
        }
        return background;
    }
    static void LaunchSystem(){
        try{Process.Start(new ProcessStartInfo("ms-search:"){UseShellExecute=true});}
        catch{MessageBox.Show("请按 Win + S 打开系统搜索。","桌面搜索");}
    }
    void CreatePopup(){
        // Only the focused text field uses a top-level window, so IMEs and keyboard focus work normally.
        popup=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,
             Background=Brushes.Transparent,ShowInTaskbar=false,SizeToContent=SizeToContent.Height,
             WindowStartupLocation=WindowStartupLocation.Manual,Title="桌面搜索",FontFamily=new FontFamily("Microsoft YaHei UI")};
        var stack=new StackPanel();stack.Children.Add(Field(true));
        list=new StackPanel();
        pane=new Border{Child=list,Margin=new Thickness(0,8,0,0),CornerRadius=new CornerRadius(17),
            Background=BrushOf("#D4243548"),Padding=new Thickness(7),BorderThickness=new Thickness(1),BorderBrush=BrushOf("#70FFFFFF")};
        stack.Children.Add(pane);popup.Content=stack;
        popup.Deactivated+=delegate{Dismiss();};
        popup.PreviewKeyDown+=delegate(object o,KeyEventArgs e){
            if(e.Key==Key.Escape){Dismiss();e.Handled=true;}
            else if(e.Key==Key.Down||e.Key==Key.Up){
                if(matches.Count>0){selected=(selected+(e.Key==Key.Up?-1:1)+matches.Count)%matches.Count;Highlight();}
                e.Handled=true;
            }else if(e.Key==Key.Enter){
                e.Handled=true;
                if(matches.Count>0)Choose(matches[selected]);
                else if(input.Text.Trim().Length==0){Dismiss();LaunchSystem();}
            }
        };
        popup.Closing+=delegate(object o,System.ComponentModel.CancelEventArgs e){
            if(!shuttingDown){e.Cancel=true;Dismiss();}
        };
    }
    bool shuttingDown;
    public void Dispose(){
        shuttingDown=true;debounce.Stop();version++;
        if(popup!=null)popup.Close();
        if(host!=null)host.Dispose();
    }
    public void Show(){
        if(popup==null)CreatePopup();
        popup.Width=width;popup.Left=left;popup.Top=top;
        input.Clear();Changed();
        idle.Opacity=0;
        popup.WindowState=WindowState.Normal;
        popup.Show();popup.Activate();
        input.Focus();Keyboard.Focus(input);
    }
    void Dismiss(){
        if(shuttingDown||popup==null)return;
        idle.Opacity=1;
        if(popup.IsVisible)popup.Hide();
        input.Clear();debounce.Stop();version++;
    }
    void Choose(Entry e){
        Dismiss();
        if(e.group==4){LaunchSystem();return;}
        if(e.group==3){
            try{Process.Start(new ProcessStartInfo("search-ms:query="+Uri.EscapeDataString(e.name)){UseShellExecute=true});}
            catch{MessageBox.Show("请按 Win + E 在资源管理器中搜索。","桌面搜索");}
        }else if(e.group==1) {
            try{Process.Start("explorer.exe","\""+e.path+"\"");}
            catch(Exception error){MessageBox.Show(error.Message,"启动应用");}
        }else Zones.Open(e.path);
    }

    static int Score(string name,string text){
        if(String.Equals(name,text,StringComparison.OrdinalIgnoreCase))return 0;
        if(name.StartsWith(text,StringComparison.OrdinalIgnoreCase))return 1;
        return name.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0?2:3;
    }
    void Changed(){
        version++;debounce.Stop();
        string q=input.Text.Trim();
        prompt.Visibility=input.Text.Length>0?Visibility.Collapsed:Visibility.Visible;
        matches.Clear();selected=0;
        if(q.Length==0){
            matches.Add(new Entry(4,"打开 Windows 搜索","Win + S"));
            Paint();return;
        }
        var desktop=files().Select(f=>new Entry(0,f.name,f.path));
        var hits=desktop.Concat(apps).Where(e=>Score(e.name,q)<3)
            .OrderBy(e=>Score(e.name,q)).ThenBy(e=>e.group).ThenBy(e=>e.name.Length)
            .GroupBy(e=>e.name,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(7);
        matches.AddRange(hits);Paint();if(Prefs.Current.Index)debounce.Start();
    }
    static List<Entry> SearchIndex(string q){
        var result=new List<Entry>();
        // The query contains a literal filename fragment, never a user-provided SQL expression.
        string term=q.Replace("'","''").Replace("%","[%]").Replace("_","[_]");
        using(var db=new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';")){
            db.Open();
            using(var cmd=db.CreateCommand()){
                cmd.CommandTimeout=3;
                cmd.CommandText="SELECT TOP 32 System.ItemPathDisplay FROM SYSTEMINDEX WHERE System.FileName LIKE '%"+term+"%' AND System.ItemUrl LIKE 'file:%'";
                using(var rows=cmd.ExecuteReader()){
                    while(rows.Read()){
                        string p=rows[0] as string;
                        if(String.IsNullOrEmpty(p)||p.Length<4||p[1]!=':'||p[2]!='\\'||p.IndexOf('"')>=0)continue;
                        string n=Path.GetFileName(p);
                        if(n.StartsWith("~$")||n.StartsWith(".")||n.Equals("desktop.ini",StringComparison.OrdinalIgnoreCase))continue;
                        if(n.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)result.Add(new Entry(2,n,p));
                    }
                }
            }
        }
        return result.OrderBy(e=>Score(e.name,q)).ThenBy(e=>e.name.Length).ToList();
    }
    async void Lookup(string q,int token){
        if(q.Length==0||matches.Count>=8)return;
        await indexLock.WaitAsync();
        try{
            if(token!=version)return;
            var extra=await Task.Run(()=>SearchIndex(q));
            if(token!=version||!popup.IsVisible)return;
            int initial=matches.Count;
            if(initial>0&&matches[initial-1].group==3)matches.RemoveAt(initial-1);
            foreach(var f in extra){
                if(matches.Count>=7)break;
                if(!matches.Any(old=>String.Equals(old.path,f.path,StringComparison.OrdinalIgnoreCase)))matches.Add(f);
            }
            Paint();
        }catch(OleDbException){/* The Explorer fallback remains available when indexing is paused. */}
        catch(Exception ex){Zones.SearchFault(ex);}
        finally{indexLock.Release();}
    }
    void Highlight(){
        for(int i=0;i<list.Children.Count;i++)
            ((Border)list.Children[i]).Background=i==selected?BrushOf("#405EDACF"):Brushes.Transparent;
    }
    void Paint(){
        list.Children.Clear();
        if(matches.Count>0&&matches[matches.Count-1].group==3)matches.RemoveAt(matches.Count-1);
        string q=input.Text.Trim();
        if(q.Length>0&&matches.Count<8)matches.Add(new Entry(3,q,""));
        selected=Math.Min(selected,Math.Max(0,matches.Count-1));
        for(int i=0;i<matches.Count;i++){
            var f=matches[i];int index=i;
            var row=new DockPanel();
            var type=Text(new[]{"桌面","应用","本机","资源管理器","Win + S"}[f.group],12,BrushOf("#CFE6F8F7"));
            type.Margin=new Thickness(12,0,0,0);DockPanel.SetDock(type,Dock.Right);row.Children.Add(type);
            string symbol=f.group==1?"\uE71D":f.group>=3?"\uE721":"\uE8A5";
            var icon=Text(symbol,17,BrushOf("#B5EBE3"));icon.FontFamily=new FontFamily("Segoe Fluent Icons");
            icon.Margin=new Thickness(0,0,12,0);DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);
            var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            text.Children.Add(Text(f.group==3?"在文件资源管理器中搜索「"+f.name+"」":f.name,14.5,Brushes.White));
            if(f.group==2)text.Children.Add(Text(f.path,11.5,BrushOf("#C9DCE6EF")));
            row.Children.Add(text);
            var frame=new Border{Height=f.group==2?54:43,Padding=new Thickness(13,0,13,0),Child=row,
                Cursor=Cursors.Hand,CornerRadius=new CornerRadius(11),ToolTip=(f.group==0||f.group==2)?f.path:f.name};
            frame.MouseMove+=delegate{if(selected!=index){selected=index;Highlight();}};
            frame.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;Choose(f);};
            list.Children.Add(frame);
        }
        pane.Visibility=matches.Count>0?Visibility.Visible:Visibility.Collapsed;Highlight();
    }
}
