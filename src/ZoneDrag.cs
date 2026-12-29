using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Linq;
using Pt=System.Drawing.Point;
using Forms=System.Windows.Forms;

partial class Zone {
    int emptySlot=-1,extra;
    int lastDropRow;
    bool systemDrag;
    Border Space(){
        return new Border{Width=TileWidth(),Height=104,Background=Brushes.Transparent,CornerRadius=new CornerRadius(9)};
    }
    internal List<Entry> Cells(){
        return grid.Children.Cast<Border>().Select(b=>b.Tag as Entry).ToList();
    }
    internal int OccupiedBefore(int slot){
        return grid.Children.Cast<Border>().Take(slot).Count(b=>b.Tag is Entry);
    }
    void PlaceSpaces(){
        foreach(int pos in Zones.Spaces[idx]){
            if(pos<grid.Children.Count)grid.Children.Insert(pos,Space());
        }
    }
    void ClearBlank(){
        if(mark!=null && mark.Tag==null)mark.Background=Brushes.Transparent;
        if(extra>0){grid.Children.RemoveRange(grid.Children.Count-extra,extra);extra=0;}
        emptySlot=-1;
    }
    bool MarkBlank(Point pos,Point view){
        if(view.Y<0 || view.Y>scroll.ActualHeight || pos.X<0 || pos.Y<0)return false;
        double width=TileWidth();
        int columns=Math.Max(1,(int)Math.Floor(Math.Max(grid.ActualWidth,scroll.ViewportWidth)/width));
        int slot=(int)Math.Floor(pos.Y/104)*columns+Math.Min(columns-1,(int)(pos.X/width));
        if(lastDropRow>0 && slot/columns>lastDropRow)return false;
        if(slot<0 || slot>grid.Children.Count+256)return false;
        if(slot<grid.Children.Count && ((Border)grid.Children[slot]).Tag!=null)return false;
        while(grid.Children.Count<=slot){grid.Children.Add(Space());extra++;}
        emptySlot=slot;
        mark=(Border)grid.Children[slot];mark.Background=ColorOf("#40BCFFF1");
        mark.BorderThickness=new Thickness(2);mark.BorderBrush=ColorOf("#E1CAFFF5");
        return true;
    }
    static bool DesktopAt(IntPtr hit){
        if(hit==IntPtr.Zero)return true;
        IntPtr root=GetAncestor(hit,2);
        if(root==GetAncestor(Zones.host,2) || root==GetShellWindow())return true;
        var name=new System.Text.StringBuilder(80);
        GetClassName(root,name,name.Capacity);
        return name.ToString()=="WorkerW" || name.ToString()=="Progman";
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder buffer,int size);
    Zone UpdateDestination(Pt now,IntPtr hit){
        Zone next=Zones.At(hit);
        if(next==null && DesktopAt(hit))next=Zones.HitTestZone(now);
        if(next!=target){
            if(target!=null)target.ClearSlot();
            target=next;
            if(target!=null){
                target.Tint(true);
                if(target==this)title.Text="调整顺序";
                // Even a full grid needs one reachable empty row during a drag.
                int columns=Math.Max(1,(int)(target.scroll.ViewportWidth/target.TileWidth()));
                target.lastDropRow=Math.Max((int)Math.Ceiling(target.scroll.ViewportHeight/104)-1,
                    (target.grid.Children.Count+columns-1)/columns);
                target.grid.MinHeight=(target.lastDropRow+1)*104;
            }
        }
        if(target!=null)target.MarkSlot(now);
        Cursor=target==null?Cursors.No:Cursors.Hand;
        return target;
    }
    internal static DataObject Transfer(Entry entry){
        if(entry==null || !Path.IsPathRooted(entry.path) ||
           (!File.Exists(entry.path) && !Directory.Exists(entry.path)))return null;
        var data=new DataObject();
        data.SetFileDropList(new StringCollection{entry.path});
        return data;
    }
    // Start OLE only over another application. Returning to the desktop cancels
    // the shell drop and commits a layout change only if a zone was targeted.
    void ExportDrag(DataObject data){
        tracker.Stop();systemDrag=true;
        if(Mouse.Captured==this)Mouse.Capture(null);
        ForceCursor=false;ClearValue(CursorProperty);
        bool internalDrop=false;
        QueryContinueDragEventHandler progress=delegate(object sender,QueryContinueDragEventArgs args){
            if(args.EscapePressed || (args.KeyStates&DragDropKeyStates.RightMouseButton)!=0){
                args.Action=DragAction.Cancel;args.Handled=true;return;
            }
            Pt now=Forms.Cursor.Position;
            var hit=WindowFromPoint(now);
            Zone over=UpdateDestination(now,hit);
            if((args.KeyStates&DragDropKeyStates.LeftMouseButton)==0){
                internalDrop=over!=null;
                args.Action=internalDrop || DesktopAt(hit)?DragAction.Cancel:DragAction.Drop;
                args.Handled=true;
            }
        };
        PreviewQueryContinueDrag+=progress;
        try{DragDrop.DoDragDrop(this,data,DragDropEffects.Copy);}
        catch(COMException){internalDrop=false;}
        finally{
            PreviewQueryContinueDrag-=progress;
            systemDrag=false;
            if(active==this)End(internalDrop);
        }
    }
}

partial class Zones {
    internal static readonly SortedSet<int>[] Spaces=Enumerable.Range(0,4).Select(i=>new SortedSet<int>()).ToArray();
    internal static Zone HitTestZone(Pt point){
        foreach(var z in windows){
            if(!Native.IsWindowVisible(z.handle))continue;
            var p=z.PointFromScreen(new Point(point.X,point.Y));
            if(p.X>=0 && p.Y>=0 && p.X<z.ActualWidth && p.Y<z.ActualHeight)return z;
        }
        return null;
    }
    static void SaveSpaces(XElement doc){
        for(int i=0;i<Spaces.Length;i++)
            foreach(int n in Spaces[i])doc.Add(new XElement("gap",new XAttribute("group",i),new XAttribute("slot",n)));
    }
    static void ReadSpaces(XElement doc){
        foreach(var set in Spaces)set.Clear();
        foreach(var gap in doc.Elements("gap")){
            int group,slot;
            if(Int32.TryParse((string)gap.Attribute("group"),out group) && group>=0 && group<4 &&
               Int32.TryParse((string)gap.Attribute("slot"),out slot) && slot>=0 && slot<=100000)
                Spaces[group].Add(slot);
        }
    }
    internal static void Pack(int group){
        var backup=Spaces[group].ToArray();Spaces[group].Clear();
        if(!Save())Spaces[group].UnionWith(backup);
        RefreshEntries();
    }
    static void StoreCells(int group,List<Entry> cells){
        Spaces[group].Clear();
        int last=cells.FindLastIndex(e=>e!=null);
        var order=new List<KeyValuePair<string,int>>();
        for(int n=0;n<=last;n++){
            if(cells[n]==null)Spaces[group].Add(n);
            else order.Add(new KeyValuePair<string,int>(cells[n].path,group));
        }
        placed.InsertRange(0,order);
    }
    internal static void MoveToSpace(Entry file,Zone origin,Zone destination,int slot){
        var from=origin.Cells();
        var to=origin==destination?from:destination.Cells();
        int old=from.FindIndex(e=>e!=null && String.Equals(e.path,file.path,StringComparison.OrdinalIgnoreCase));
        if(old<0 || slot<0 || slot>to.Count+256 || (slot<to.Count && to[slot]!=null))return;
        var previous=placed.ToArray();
        var gaps=Spaces.Select(s=>s.ToArray()).ToArray();
        from[old]=null;
        while(to.Count<=slot)to.Add(null);
        to[slot]=file;
        var paths=new HashSet<string>(to.Concat(from).Where(e=>e!=null).Select(e=>e.path),StringComparer.OrdinalIgnoreCase);
        placed.RemoveAll(p=>paths.Contains(p.Key));
        if(origin!=destination)StoreCells(origin.Number,from);
        StoreCells(destination.Number,to);
        if(!Save()){
            placed.Clear();placed.AddRange(previous);
            for(int i=0;i<4;i++){Spaces[i].Clear();Spaces[i].UnionWith(gaps[i]);}
            return;
        }
        RefreshEntries();destination.Reveal(slot);
    }
}
