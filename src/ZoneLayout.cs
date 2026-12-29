using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Xml.Linq;
using Forms=System.Windows.Forms;
using Pt=System.Drawing.Point;
using Box=System.Drawing.Rectangle;

partial class Zone {
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Pt p);
    const int West=1,East=2,North=4,South=8,MoveTitle=16,MoveIcon=32;
    internal static Zone active;
    readonly DispatcherTimer tracker=new DispatcherTimer(DispatcherPriority.Input);
    Box bounds, startBox;
    int opacity=35, mode, folderStyle;
    internal string FolderColor {get{return FolderArt.Names[folderStyle];}}
    bool moved,secondClick;
    Pt origin;
    Entry item;
    Border source;
    Zone target;
    readonly Border header=new Border();
    static int Clamp(int n,int lo,int hi){return Math.Max(lo,Math.Min(n,hi));}
    static double Scale {get{return Native.GetDpiForWindow(Zones.host)/96.0;}}
    static int Px(double dip){return (int)Math.Round(dip*Scale);}
    static Box Area {get{return Forms.Screen.PrimaryScreen.WorkingArea;}}
    static readonly DropShadowEffect Ink=CreateInk();
    static DropShadowEffect CreateInk(){
        var e=new DropShadowEffect {Color=Color.FromRgb(14,20,35),Opacity=.96,BlurRadius=4,ShadowDepth=1,Direction=275};
        e.Freeze();return e;
    }
    void Tint(bool selected=false){
        outer.Background=new SolidColorBrush(Color.FromArgb((byte)Math.Round(2.55*(selected?55:opacity)),selected?(byte)15:(byte)45,selected?(byte)115:(byte)61,selected?(byte)122:(byte)82));
        outer.BorderBrush=ColorOf(selected?"#FFE2FFFF":"#75FFFFFF");
        header.Background=ColorOf(selected?"#7027B7AA":"#16FFFFFF");
        title.Text=selected?"放入「"+caption+"」":caption;
    }
    void Options(ContextMenu menu){
        var levels=new MenuItem{Header="背景不透明度"};
        foreach(int value in new[]{15,25,35,45,55,70,85}){
            int v=value;
            var choice=Menu(v+"%"+(v==35?"  默认":""),delegate{opacity=v;Tint();Zones.Save();});
            choice.IsCheckable=true;
            levels.SubmenuOpened+=delegate{choice.IsChecked=opacity==v;};
            levels.Items.Add(choice);
        }
        menu.Items.Add(levels);
        var styles=new MenuItem{Header="文件夹图标"};
        foreach(int i in Enumerable.Range(0,FolderArt.Names.Length).OrderBy(k=>FolderArt.Icons[k]==null)){
            int index=i;
            var option=Menu(FolderArt.Names[i],delegate{SetFolderStyle(index);});
            option.IsCheckable=true;
            if(FolderArt.Icons[i]!=null)option.Icon=new Image{Source=FolderArt.Icons[i],Width=18,Height=18};
            styles.SubmenuOpened+=delegate{option.IsChecked=folderStyle==index;};
            styles.Items.Add(option);
        }
        if(Prefs.Current.Color)menu.Items.Add(styles);
        menu.Items.Add(Menu("恢复此区默认位置和大小",delegate{ResetBox();Zones.Save();}));
        menu.Items.Add(Menu("恢复四区默认位置和大小",Zones.ResetBoxes));
        header.ToolTip="拖动标题移动 · 单击折叠 · 拖边或角缩放 · 右键改名或调整样式";
        header.Cursor=Cursors.SizeAll;
        arrow.Cursor=Cursors.Hand;
        header.Child.Effect=Ink;
        Tint();
        tracker.Interval=TimeSpan.FromMilliseconds(16);
        tracker.Tick+=delegate{Track(false);};
        PreviewMouseMove+=delegate(object sender,MouseEventArgs e){
            if(active!=null)return;
            int edge=Edges(e.GetPosition(this));
            if(edge==0){ForceCursor=false;ClearValue(CursorProperty);return;}
            ForceCursor=true;
            Cursor=edge==West||edge==East?Cursors.SizeWE:edge==North||edge==South?Cursors.SizeNS:
                edge==(West|North)||edge==(East|South)?Cursors.SizeNWSE:Cursors.SizeNESW;
        };
        PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
            int edge=Edges(e.GetPosition(this));
            if(edge!=0)Begin(edge,e,null,null);
        };
        header.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
            if(IsFocusedView){
                e.Handled=true;
                if(arrow.IsMouseOver)Fold(true);
                return;
            }
            Begin(MoveTitle,e,null,null);
        };
        PreviewMouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){if(active!=null){active.Track(true);e.Handled=true;}};
        PreviewMouseRightButtonDown+=delegate(object sender,MouseButtonEventArgs e){if(active!=null && !active.systemDrag){active.End(false);e.Handled=true;}};
    }
    void SetFolderStyle(int index){
        if(folderStyle==index)return;
        int old=folderStyle;
        folderStyle=index;
        if(!Zones.Save()){folderStyle=old;return;}
        Fill(Entries());
    }
    int Edges(Point p){
        if(IsFocusedView)return 0;
        double x=p.X,y=p.Y,w=ActualWidth,h=ActualHeight;
        int side=x<7?West:x>w-6?East:0;
        if(closed)return side;
        if((x<17||x>w-17)&&(y<17||y>h-17))return (x<17?West:East)|(y<17?North:South);
        return side|(y<6?North:y>h-9?South:0);
    }
    void Begin(int kind,MouseButtonEventArgs e,Entry file,Border tile){
        e.Handled=true;
        if(active!=null)active.End(false);
        active=this;mode=kind;item=file;source=tile;origin=Forms.Cursor.Position;
        startBox=bounds;moved=false;secondClick=e.ClickCount==2;
        // Only our own mouse gesture. Never publish file paths to shell drag-and-drop.
        Native.SetWindowPos(handle,IntPtr.Zero,0,0,0,0,0x13);
        Mouse.Capture(this,CaptureMode.Element);
        tracker.Start();
    }
    void Track(bool release){
        if(active!=this || systemDrag)return;
        if(GetAsyncKeyState(27)<0 || GetAsyncKeyState(2)<0){End(false);return;}
        Pt now=Forms.Cursor.Position;
        int dx=now.X-origin.X,dy=now.Y-origin.Y;
        if(!moved && (Math.Abs(dx)>=Px(SystemParameters.MinimumHorizontalDragDistance) ||
                      Math.Abs(dy)>=Px(SystemParameters.MinimumVerticalDragDistance))){
            if(mode==MoveIcon && !Prefs.Current.Drag){End(false);return;}
            moved=true;ForceCursor=true;
            if(mode==MoveIcon){source.Opacity=.42;ToolTipService.SetIsEnabled(source,false);title.Text="拖动排序或换区";}
            if(mode==MoveTitle)Cursor=Cursors.SizeAll;
        }
        if(moved){
            if(mode==MoveIcon){
                IntPtr hit=WindowFromPoint(now);
                if(UpdateDestination(now,hit)==null && !DesktopAt(hit) && !release && GetAsyncKeyState(1)<0){
                    var transfer=Transfer(item);
                    if(transfer!=null){ExportDrag(transfer);return;}
                }
            }else{
                var a=Area;
                int x=startBox.Left,y=startBox.Top,r=startBox.Right,b=startBox.Bottom;
                if(mode==MoveTitle){
                    bounds=new Box(x+dx,y+dy,startBox.Width,startBox.Height);
                }else{
                    if((mode&West)!=0)x=Clamp(x+dx,a.Left,r-Px(218));
                    if((mode&East)!=0)r=Clamp(r+dx,x+Px(218),a.Right);
                    if((mode&North)!=0)y=Clamp(y+dy,a.Top,b-Px(179));
                    if((mode&South)!=0)b=Clamp(b+dy,y+Px(179),a.Bottom);
                    bounds=Box.FromLTRB(x,y,r,b);
                }
                if(bounds!=last)ArrangeZone();
            }
        }
        if(release || GetAsyncKeyState(1)>=0)End(true);
    }
    void End(bool accept){
        tracker.Stop();active=null;
        if(Mouse.Captured==this)Mouse.Capture(null);
        if(source!=null){source.Opacity=1;ToolTipService.SetIsEnabled(source,true);}
        ForceCursor=false;ClearValue(CursorProperty);
        int blank=target==null?-1:target.emptySlot;
        int slot=target==null?-1:target.OccupiedBefore(target.insertion);
        if(target!=null)target.ClearSlot();
        title.Text=caption;
        Zone drop=target;target=null;
        Entry file=item;item=null;source=null;
        if(!accept){bounds=startBox;ArrangeZone();return;}
        if(mode==MoveIcon){
            if(moved && drop!=null && blank>=0)Zones.MoveToSpace(file,this,drop,blank);
            else if(moved && drop!=null)Zones.InsertAt(file,drop,slot);
            else if(!moved && secondClick)Zones.Open(file.path);
        }else if(moved)Zones.Save();
        else if(mode==MoveTitle)Fold(!closed);
    }
    int insertion;
    Border mark;
    DateTime nextPage;
    public List<Entry> Entries(){
        return grid.Children.Cast<Border>().Select(t=>t.Tag).OfType<Entry>().ToList();
    }
    void ClearMark(){
        ClearBlank();
        if(mark!=null){mark.BorderThickness=new Thickness(0);mark.BorderBrush=null;mark=null;}
    }
    void ClearSlot(){ClearMark();lastDropRow=0;grid.MinHeight=0;Tint();}
    void MarkSlot(Pt pointer){
        ClearMark();insertion=0;
        if(FoldedView)return;
        Point mouse=new Point(pointer.X,pointer.Y);
        var view=scroll.PointFromScreen(mouse);
        if(DateTime.UtcNow>nextPage && view.Y>=0 && view.Y<=scroll.ActualHeight){
            int direction=view.Y<21?-1:view.Y>scroll.ActualHeight-21?1:0;
            if(direction!=0){
                scroll.ScrollToVerticalOffset(scroll.VerticalOffset+direction*52);
                nextPage=DateTime.UtcNow.AddMilliseconds(190);
            }
        }
        var pos=grid.PointFromScreen(mouse);
        if(MarkBlank(pos,view)||grid.Children.Count==0)return;
        int originIndex=active==this && source!=null?grid.Children.IndexOf(source):-1;
        bool after=false;
        for(int i=0;i<grid.Children.Count;i++){
            var tile=(Border)grid.Children[i];
            var start=tile.TranslatePoint(new Point(),grid);
            mark=tile;
            // Dropping on an adjacent icon's center should take its place in either direction.
            double threshold=originIndex<0||i==originIndex?.5:i>originIndex?.30:.70;
            if(view.Y<0 || pos.Y<start.Y || (pos.Y<start.Y+tile.ActualHeight && pos.X<start.X+tile.ActualWidth*threshold)){
                insertion=i;after=false;break;
            }
            after=true;insertion=i+1;
        }
        mark.BorderBrush=Brushes.White;
        mark.BorderThickness=after?new Thickness(0,0,3,0):new Thickness(3,0,0,0);
    }
    internal int Number {get{return idx;}}
    internal void Reveal(int slot){
        if(FoldedView){closed=false;ArrangeZone();}
        UpdateLayout();
        if(slot>=0&&slot<grid.Children.Count)((Border)grid.Children[slot]).BringIntoView();
    }
    Box last;
    internal Box DefaultBox(){
        var work=Area;
        double gap=Math.Min(28,Math.Floor(work.Height/Scale*.027));
        double full=Math.Min(393,Math.Floor(work.Height/Scale*.43));
        int w=Px(Math.Min(412,Math.Floor(work.Width/Scale*.315)));
        int edge=(int)Math.Round(work.Width*.022);
        return new Box(idx%2==0?work.Left+edge:work.Right-edge-w,work.Top+Px(gap*1.45+(idx>=2?full+gap:0)),w,Px(full));
    }
    double TileWidth(){
        double available=Width-30;
        int columns=Math.Max(1,(int)Math.Floor(available/107));
        if(available>=184 && columns==1)columns=2;
        return Math.Floor(available/columns);
    }
    public void ArrangeZone(){
        var area=Area;
        if(bounds.IsEmpty)bounds=DefaultBox();
        int w=Math.Min(area.Width,Math.Max(Px(218),bounds.Width));
        int h=Math.Min(area.Height,Math.Max(Px(179),bounds.Height));
        bounds=new Box(Clamp(bounds.X,area.Left,area.Right-w),Clamp(bounds.Y,area.Top,area.Bottom-h),w,h);
        last=bounds;
        var display=DisplayBox(area);
        w=display.Width;h=display.Height;
        UpdateViewButton();
        Pt at=display.Location;
        Native.ScreenToClient(Zones.host,ref at);
        scroll.Visibility=FoldedView?Visibility.Collapsed:Visibility.Visible;
        arrow.Text=FoldedView?"▾":"▴";
        if(FoldedView)h=Px(52);
        Width=w/Scale;Height=h/Scale;
        double tileWidth=TileWidth();
        foreach(FrameworkElement tile in grid.Children)tile.Width=tileWidth;
        int flags=focused!=null && !IsFocusedView?0x94:0x54;
        if(!Native.SetWindowPos(handle,IntPtr.Zero,at.X,at.Y,w,h,flags))throw new Exception("Position failed");
    }
    internal void ResetBox(){if(IsFocusedView)RestoreView();bounds=DefaultBox();closed=false;ArrangeZone();}
    internal void ShowFirst(){
        if(FoldedView){closed=false;ArrangeZone();}
        scroll.ScrollToTop();
    }
    internal void RestoreBox(XElement node){
        if(node==null)return;
        string savedName=(string)node.Attribute("name");
        if(!String.IsNullOrWhiteSpace(savedName) && savedName.Length<=24 && !savedName.Any(Char.IsControl))
            ApplyCaption(savedName.Trim());
        var area=Area;
        int w=(int)node.Attribute("screenW"),h=(int)node.Attribute("screenH");
        if(w<=0||h<=0)return;
        Func<string,int,int,int> scaled=(key,dim,prev)=>(int)Math.Round(((double)node.Attribute(key))*dim/prev);
        bounds=new Box(area.X+scaled("x",area.Width,w),area.Y+scaled("y",area.Height,h),scaled("w",area.Width,w),scaled("h",area.Height,h));
        int style;
        folderStyle=Int32.TryParse((string)node.Attribute("folderStyle"),out style) && style>=0 && style<FolderArt.Names.Length?style:0;
        opacity=Clamp((int)node.Attribute("opacity"),15,85);closed=(bool)node.Attribute("folded");Tint();
    }
    internal XElement Serialize(){
        var a=Area;
        return new XElement("zone",new XAttribute("id",idx),new XAttribute("name",caption),new XAttribute("x",bounds.X-a.X),new XAttribute("y",bounds.Y-a.Y),
            new XAttribute("w",bounds.Width),new XAttribute("h",bounds.Height),new XAttribute("screenW",a.Width),new XAttribute("screenH",a.Height),
            new XAttribute("opacity",opacity),new XAttribute("folded",closed),new XAttribute("folderStyle",folderStyle));
    }
}

partial class Zones {
    // Path -> group. Only layout.xml and its local backup are written on drop.
    static readonly string layoutFile=Path.Combine(Prefs.Data,"layout.xml");
    static readonly List<KeyValuePair<string,int>> placed=new List<KeyValuePair<string,int>>();
    static readonly string[] labels={"当前项目","参考资料","临时收件","常用工具"};
    static XElement layout;
    public static string[] Labels {get{return labels;}}
    public static Zone At(IntPtr h){return windows.FirstOrDefault(z=>z.handle==h);}
    public static void ResetBoxes(){foreach(var z in windows)z.ResetBox();Save();}
    static void ReadLayout(){
        foreach(string file in new[]{layoutFile,layoutFile+".bak"}){
            if(!File.Exists(file))continue;
            try{
                var doc=XElement.Load(file);
                if(doc.Name!="desktop")continue;
                var entries=new List<KeyValuePair<string,int>>();
                foreach(var pair in doc.Elements("assign")){
                    string key=(string)pair.Attribute("path");
                    int g=(int)pair.Attribute("group");
                    if(!String.IsNullOrEmpty(key)&&g>=0&&g<4)entries.Add(new KeyValuePair<string,int>(key,g));
                }
                foreach(var n in doc.Elements("zone")){
                    foreach(string key in new[]{"id","screenW","screenH","x","y","w","h","opacity"})Int32.Parse(n.Attribute(key).Value);
                    Boolean.Parse(n.Attribute("folded").Value);
                }
                ReadRouting(doc);layout=doc;placed.Clear();placed.AddRange(entries);return;
            }catch(Exception){continue;}
        }
    }
    public static bool Save(){
        try{
            var doc=new XElement("desktop",windows.Select(z=>z.Serialize()),
                placed.Select(p=>new XElement("assign",new XAttribute("path",p.Key),new XAttribute("group",p.Value))));
            SaveRouting(doc);
            string temp=layoutFile+".pending";
            doc.Save(temp);
            if(File.Exists(layoutFile))File.Replace(temp,layoutFile,layoutFile+".bak");
            else File.Move(temp,layoutFile);
            layout=doc;return true;
        }catch(Exception e){
            MessageBox.Show("无法保存分区布局。原文件未修改。\n"+e.Message,"桌面分区");return false;
        }
    }
    public static void Assign(Entry f,int group){
        var previous=placed.ToArray();
        placed.RemoveAll(p=>String.Equals(p.Key,f.path,StringComparison.OrdinalIgnoreCase));
        if(group>=0)placed.Insert(0,new KeyValuePair<string,int>(f.path,group));
        if(!Save()){placed.Clear();placed.AddRange(previous);return;}
        RefreshEntries();
        if(group>=0){windows[group].ShowFirst();Save();}
    }
    static List<Entry> found=new List<Entry>();
    public static void InsertAt(Entry f,Zone destination,int slot){
        var items=destination.Entries();
        int previous=items.FindIndex(t=>String.Equals(t.path,f.path,StringComparison.OrdinalIgnoreCase));
        slot=Math.Max(0,Math.Min(items.Count,slot));
        if(previous>=0){
            if(previous<slot)slot--;
            if(previous==slot)return;
            items.RemoveAt(previous);
        }
        items.Insert(slot,f);
        var snapshot=placed.ToArray();
        var keys=new HashSet<string>(items.Select(t=>t.path),StringComparer.OrdinalIgnoreCase);
        placed.RemoveAll(p=>keys.Contains(p.Key));
        placed.InsertRange(0,items.Select(t=>new KeyValuePair<string,int>(t.path,destination.Number)));
        if(!Save()){placed.Clear();placed.AddRange(snapshot);return;}
        RefreshEntries();destination.Reveal(destination.Cells().FindIndex(e=>e!=null && String.Equals(f.path,e.path,StringComparison.OrdinalIgnoreCase)));
        Save();
    }
    static void RefreshEntries(){
        var order=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        for(int j=0;j<placed.Count;j++)order[placed[j].Key]=j;
        var sorted=new List<Entry>();
        foreach(var f in found){
            int j;
            if(order.TryGetValue(f.path,out j))sorted.Add(new Entry(placed[j].Value,f.name,f.path,j-placed.Count,f.plainFolder));
            else sorted.Add(f);
        }
        for(int i=0;i<windows.Count;i++)
            windows[i].Fill(sorted.Where(f=>f.group==i).OrderBy(f=>f.rank).ThenBy(f=>f.name,StringComparer.CurrentCultureIgnoreCase));
    }
}
