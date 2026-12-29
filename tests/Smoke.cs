using System.Windows.Controls;using System.Windows.Input;using System.Windows.Media;
using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Collections.Generic;
using System.Linq;
partial class Zone {
 public void TestPointer(){
  UpdateLayout();
  active=this;
  source=(System.Windows.Controls.Border)grid.Children[0];
  var second=(System.Windows.Controls.Border)grid.Children[1];
  var center=second.PointToScreen(new Point(second.ActualWidth/2,second.ActualHeight/2));
  MarkSlot(new System.Drawing.Point((int)center.X,(int)center.Y));
  if(insertion!=2)throw new Exception("center drop forward: "+insertion);
  ClearSlot();
  var first=source;
  source=second;
  center=first.PointToScreen(new Point(first.ActualWidth/2,first.ActualHeight/2));
  MarkSlot(new System.Drawing.Point((int)center.X,(int)center.Y));
  if(insertion!=0)throw new Exception("center drop back: "+insertion);
  ClearSlot();active=null;source=null;
  var cm=new System.Windows.Controls.ContextMenu();
  BuildMenu(cm,new Entry(0,"test",Path.Combine(Zones.desk,"test")));
  if(!cm.Items.OfType<System.Windows.Controls.MenuItem>().Any(m=>m.Header.ToString().Contains("回收站")))throw new Exception("missing menu");
  Console.WriteLine("Pointer forward/back and context menu OK");
 }
}
class TestRun {
 [STAThread] static void Main(){
   try{
    var guard=new ZoneRecycle.Guard();
    if(guard.PreDeleteItem(0,IntPtr.Zero)==0||guard.PreDeleteItem(0x80,IntPtr.Zero)!=0)throw new Exception("Veto failed");
    if(ZoneRecycle.CanOffer(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))||ZoneRecycle.CanOffer("shell:RecycleBinFolder"))throw new Exception("System locations allowed");
    if(!ZoneRecycle.CanOffer(Path.Combine(Zones.desk,"Probe")))throw new Exception("Desktop ineligible");
    Console.WriteLine("System locations blocked, desktop allowed, recycle flag veto verified");
    Prefs.Current.Recycle=true;
    Zones.CheckOrder();
   }catch(Exception e){Console.WriteLine(e.ToString());Environment.ExitCode=1;}
 }
}
partial class Zones{
 internal static void CheckOrder(){
    var a=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
    TestFeatures.Run();
    var p=new HwndSourceParameters("Offscreen tests"){WindowStyle=unchecked((int)0x80000000)};p.SetSize(2500,1600);p.SetPosition(-20000,-20000);
    using(var parent=new HwndSource(p)){
       host=parent.Handle;
       foreach(string n in labels){var z=new Zone(windows.Count,n);windows.Add(z);z.Attach();}
       found=Enumerable.Range(0,18).Select(i=>new Entry(0,"Test"+i.ToString("D2"),"X:\\item"+i,5,i==0)).ToList();
       RefreshEntries();
       var w=windows[0]; w.TestPointer();w.TestHover();w.TestView(windows[1],System.IO.Path.Combine(Prefs.Data,"layout.xml"));
       var f=found[2];
       InsertAt(f,w,0);if(w.Entries()[0].path!=f.path)throw new Exception("move earlier");
       InsertAt(f,w,9);if(w.Entries()[8].path!=f.path)throw new Exception("move later");
       InsertAt(f,w,18);if(w.Entries().Last().path!=f.path)throw new Exception("move last");
       placed.Clear();ReadLayout();RefreshEntries();
       if(w.Entries().Last().path!=f.path)throw new Exception("restart restore");
       InsertAt(f,windows[2],0);
       if(w.Entries().Count!=17||windows[2].Entries().Single().path!=f.path)throw new Exception("cross group");
       w.CheckFolders(windows[1]); CheckInbox(); Console.WriteLine("Reorder earlier/later/last, save-reload and cross-group OK");
    }
 }
}
partial class Zone{
 static void Pump(int duration){
    var frame=new System.Windows.Threading.DispatcherFrame();
    var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(duration)};
    timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();
    System.Windows.Threading.Dispatcher.PushFrame(frame);
 }
 public void TestHover(){
    UpdateLayout();
    var first=(Border)grid.Children[0];var second=(Border)grid.Children[1];
    var panel=(StackPanel)first.Child;
    var icon=(Image)panel.Children[0];var label=panel.Children[1];
    var before=second.TranslatePoint(new Point(),grid);var title=label.TranslatePoint(new Point(),grid);
    Action<bool> raise=delegate(bool enter){
        var arg=new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount);
        arg.RoutedEvent=enter?Mouse.MouseEnterEvent:Mouse.MouseLeaveEvent;
        first.RaiseEvent(arg);
    };
    raise(true);Pump(280);UpdateLayout();
    var scale=(ScaleTransform)icon.RenderTransform;
    var glow=(System.Windows.Media.Effects.DropShadowEffect)icon.Effect;
    Console.WriteLine("Animation enabled={0}, hover={1}, glow={2}, background={3}",SystemParameters.ClientAreaAnimation,scale.ScaleX,glow.Opacity,first.Background.Opacity);
    if(scale.ScaleX!=1.10||scale.ScaleY!=1.10||glow.Opacity!=.55||first.Background.Opacity!=.21)throw new Exception("highlight failed");
    if(second.TranslatePoint(new Point(),grid)!=before||label.TranslatePoint(new Point(),grid)!=title)throw new Exception("layout moved");
    raise(false);Pump(38);raise(true);Pump(30);raise(false);Pump(300);
    if(scale.ScaleX!=1||scale.ScaleY!=1||icon.Effect!=null||first.Background.Opacity!=0)throw new Exception("reset failed");
    active=this;raise(true);if(icon.Effect!=null)throw new Exception("drag glow");active=null;
    raise(true);Pump(210);if(scale.ScaleX!=1.1)throw new Exception("re-entry failed");raise(false);Pump(230);
    Console.WriteLine("No shift, leave, rapid hover, drag guard and re-entry OK");
 }
}
partial class Zone {
 ImageSource DisplayedIcon(int i){
    return ((Image)((StackPanel)((Border)grid.Children[i]).Child).Children[0]).Source;
 }
 public void CheckFolders(Zone other){
    var f=Entries()[0];
    if(!f.plainFolder||DisplayedIcon(0)!=FolderArt.Icons[0] || DisplayedIcon(1) is DrawingImage)throw new Exception("plain detection");
    SetFolderStyle(1);
    if(DisplayedIcon(0)!=FolderArt.Icons[1])throw new Exception("switch");
    var doc=System.Xml.Linq.XElement.Load(System.IO.Path.Combine(Prefs.Data,"layout.xml"));
    var node=doc.Elements("zone").First();
    SetFolderStyle(3);
    if(DisplayedIcon(0) is DrawingImage)throw new Exception("shell style");
    RestoreBox(node);Fill(Entries());
    if(DisplayedIcon(0)!=FolderArt.Icons[1])throw new Exception("style reload");
    other.SetFolderStyle(2);
    Zones.InsertAt(f,other,0);
    if(other.DisplayedIcon(0)!=FolderArt.Icons[2]||other.Entries().First().path!=f.path)throw new Exception("cross-zone folder");
    SetFolderStyle(4);
    if(FolderColor!="珊瑚粉")throw new Exception("coral style");
    Console.WriteLine("4 themed folders, native fallback, style persistence and cross-zone drag OK");
 }
}
partial class Zone {
    void ClickZoom(){
        var input=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left);
        input.RoutedEvent=Mouse.MouseDownEvent;
        zoomButton.RaiseEvent(input);
        Pump(90);
    }
    public void TestView(Zone other,string settings){
        var original=Entries();
        string name=caption;
        if(Rename("   ")==null || Rename(other.caption)==null)throw new Exception("invalid name accepted");
        if(Rename("  资料_A & B  ")!=null || title.Text!="资料_A & B" || Zones.Labels[idx]!=caption)
            throw new Exception("rename");
        var saved=System.Xml.Linq.XElement.Load(settings).Elements("zone").First();
        ApplyCaption(name);
        RestoreBox(saved);
        if(caption!="资料_A & B")throw new Exception("restore name");
        var legacy=new System.Xml.Linq.XElement(saved);
        legacy.Attribute("name").Remove();
        RestoreBox(legacy);
        var sample=Enumerable.Range(0,30).Select(i=>new Entry(0,"文件夹 "+i,"sample"+i,3,true)).ToArray();
        Fill(sample);UpdateLayout();Pump(100);scroll.ScrollToVerticalOffset(208);Pump(100);
        double offset=scroll.VerticalOffset,width=Width,height=Height;
        var initial=Serialize().ToString();
        ClickZoom();
        if(!IsFocusedView || width>=Width || height>=Height || scroll.VerticalOffset!=0 || initial!=Serialize().ToString())
            throw new Exception("zoom or persisted geometry");
        if(Native.IsWindowVisible(other.handle))throw new Exception("overlapping zones");
        Console.WriteLine("30 entries: {0:0} x {1:0} => {2:0} x {3:0}, scroll range in focus {4}",width,height,Width,Height,scroll.ScrollableHeight);
        if(Rename(name)!=null || (int)System.Xml.Linq.XElement.Load(settings).Elements("zone").First().Attribute("w")!=bounds.Width)
            throw new Exception("rename while zoomed");
        ClickZoom();
        if(IsFocusedView || Width!=width || Height!=height || Math.Abs(scroll.VerticalOffset-offset)>1)
            throw new Exception("scroll restore "+offset+" -> "+scroll.VerticalOffset);
        Fold(true);ClickZoom();
        if(FoldedView || !closed || scroll.Visibility!=Visibility.Visible)throw new Exception("folded view");
        RestoreView();Pump(80);
        if(!FoldedView || scroll.Visibility!=Visibility.Collapsed)throw new Exception("fold restore");
        Fold(false);Fill(original);scroll.ScrollToTop();Pump(80);
        if(!Entries().Select(e=>e.path).SequenceEqual(original.Select(e=>e.path)))throw new Exception("changed paths");
        Console.WriteLine("Rename, legacy XML, restore name, focus/restore, scroll and fold OK");
    }
}
partial class Zone {
    internal void CheckBlank(int cell){
        UpdateLayout();Pump(50);
        int cols=(int)Math.Floor(grid.ActualWidth/TileWidth());
        var pt=grid.PointToScreen(new Point((cell%cols+.5)*TileWidth(),(cell/cols+.5)*104));
        MarkSlot(new System.Drawing.Point((int)pt.X,(int)pt.Y));
        if(emptySlot!=cell)throw new Exception("wrong drop cell: "+emptySlot+" expected "+cell+" cols "+cols);
        ClearSlot();
        if(!outer.ContextMenu.Items.OfType<MenuItem>().Any(m=>m.Header.ToString()=="新建") ||
           !header.ContextMenu.Items.OfType<MenuItem>().Any(m=>m.Header.ToString()=="新建"))throw new Exception("new menu missing");
    }
}
partial class Zones {
    [System.Runtime.InteropServices.DllImport("shell32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern uint DragQueryFile(IntPtr handle,uint file,System.Text.StringBuilder text,uint chars);
    [System.Runtime.InteropServices.DllImport("ole32.dll")]
    static extern void ReleaseStgMedium(ref System.Runtime.InteropServices.ComTypes.STGMEDIUM data);
    static void TestDropTarget(string file){
        var transfer=Zone.Transfer(new Entry(0,"sample",file));
        var target=(System.Runtime.InteropServices.ComTypes.IDataObject)transfer;
        var fmt=new System.Runtime.InteropServices.ComTypes.FORMATETC{
            cfFormat=15,dwAspect=System.Runtime.InteropServices.ComTypes.DVASPECT.DVASPECT_CONTENT,
            tymed=System.Runtime.InteropServices.ComTypes.TYMED.TYMED_HGLOBAL,lindex=-1};
        System.Runtime.InteropServices.ComTypes.STGMEDIUM medium;
        target.GetData(ref fmt,out medium);
        try{
            var path=new System.Text.StringBuilder(512);
            DragQueryFile(medium.unionmember,0,path,512);
            if(path.ToString()!=file || !File.Exists(file))throw new Exception("native FileDrop mismatch");
        }finally{ReleaseStgMedium(ref medium);}
        if(Zone.Transfer(new Entry(0,"shell","shell:RecycleBinFolder"))!=null)throw new Exception("virtual entry exported");
    }
    static void CheckInbox(){
        string sandbox=Path.Combine(dir,"sandbox-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(sandbox);
        string txt=DesktopCreator.Create(sandbox,"演示",".txt");
        File.WriteAllText(txt,"original");
        foreach(var invalid in new[]{"演示","..\\escape","CON","test:stream",Path.Combine(sandbox,"nested"),"desktop.ini"}){
            bool refused=false;
            try{DesktopCreator.Create(sandbox,invalid,invalid=="desktop.ini"?"*":".txt");}catch(IOException){refused=true;}
            if(!refused)throw new Exception("invalid or duplicate name accepted");
        }
        TestDropTarget(txt);
        if(File.ReadAllText(txt)!="original")throw new Exception("overwritten");
        if(!Directory.Exists(DesktopCreator.Create(sandbox,"资料","")))throw new Exception("folder");
        foreach(var ext in new[]{".docx",".xlsx",".pptx",".md",".csv","*"}){
            string file=DesktopCreator.Create(sandbox,ext=="*"?"test.py":"test",ext);
            if(!File.Exists(file))throw new Exception("missing file "+ext);
            if(ext==".xlsx"||ext==".docx"||ext==".pptx"){
                using(var package=System.IO.Packaging.Package.Open(file,FileMode.Open,FileAccess.Read)){
                    if(!package.GetRelationships().Any())throw new Exception("missing document "+ext);
                }
            }
        }
        Console.WriteLine("Create, non-overwrite, native CF_HDROP receiver OK");
        placed.Clear();known=null;Inbox=2;foreach(var gaps in Spaces)gaps.Clear();
        var initial=Enumerable.Range(0,3).Select(i=>new Entry(0,"test"+i,Path.Combine(desk,"test"+i+".txt"))).ToList();
        RouteEntries(initial);
        if(windows[0].Entries().Count!=3)throw new Exception("old items reclassified");
        var folder=windows[0];
        folder.CheckBlank(5);
        MoveToSpace(initial[0],folder,folder,5);
        if(folder.Cells().Count!=6 || folder.Cells()[0]!=null || folder.Cells()[5].path!=initial[0].path)throw new Exception("blank position");
        ReadLayout();RefreshEntries();
        if(folder.Cells()[5].path!=initial[0].path || folder.Entries().Count!=3)throw new Exception("slot not persisted");
        windows[1].CheckBlank(4);
        MoveToSpace(initial[0],folder,windows[1],4);
        if(windows[1].Cells()[4].path!=initial[0].path||folder.Entries().Count!=2)throw new Exception("cross blank");
        Pack(1);if(windows[1].Cells().Count!=1)throw new Exception("pack");
        var added=new Entry(1,"report",Path.Combine(desk,"test-incoming.pdf"));
        initial.Add(added);RouteEntries(initial);
        if(windows[2].Entries().First().path!=added.path)throw new Exception("wrong inbox");
        ChangeInbox(0);ReadLayout();
        var next=new Entry(3,"new",Path.Combine(desk,"test-new.lnk"));
        initial.Add(next);RouteEntries(initial);
        if(windows[0].Entries().First().path!=next.path || windows[2].Entries().First().path!=added.path)throw new Exception("changed inbox");
        var own=new Entry(0,"create",Path.Combine(desk,"test-here.md"));
        initial.Add(own);explicitTargets[own.path]=3;RouteEntries(initial);ReadLayout();RouteEntries(initial);
        if(windows[3].Entries().First().path!=own.path)throw new Exception("direct creation override");
        if(windows.Sum(w=>w.Entries().Count)!=initial.Count)throw new Exception("missing/duplicate items");
        Console.WriteLine("Baseline, blank-cell pointer, cross-zone, pack, startup routing, inbox change and local override OK");
    }
}
