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
       var w=windows[0]; w.TestPointer();w.TestHover();
       var f=found[2];
       InsertAt(f,w,0);if(w.Entries()[0].path!=f.path)throw new Exception("move earlier");
       InsertAt(f,w,9);if(w.Entries()[8].path!=f.path)throw new Exception("move later");
       InsertAt(f,w,18);if(w.Entries().Last().path!=f.path)throw new Exception("move last");
       placed.Clear();ReadLayout();RefreshEntries();
       if(w.Entries().Last().path!=f.path)throw new Exception("restart restore");
       InsertAt(f,windows[2],0);
       if(w.Entries().Count!=17||windows[2].Entries().Single().path!=f.path)throw new Exception("cross group");
       w.CheckFolders(windows[1]); Console.WriteLine("Reorder earlier/later/last, save-reload and cross-group OK");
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
