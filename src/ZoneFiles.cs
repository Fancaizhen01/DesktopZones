using System;
using System.IO;
using System.IO.Packaging;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml.Linq;

partial class Zone {
    internal void UpdateCount(){
        int total=grid.Children.OfType<Border>().Count(b=>b.Tag is Entry);
        count.Text=(Zones.Inbox==idx?"收件 · ":"")+total;
        count.ToolTip=Zones.Inbox==idx?"保存到桌面的新文件会显示在这里":"右键标题可设为收件分区";
    }
    void AddNewMenu(ContextMenu menu,bool settings){
        var create=new MenuItem{Header="新建"};
        foreach(string suffix in new[]{"", ".txt", ".docx", ".xlsx", ".pptx", ".md", ".csv", "*"}){
            string ext=suffix;
            string label=DesktopCreator.Label(ext);
            create.Items.Add(Menu(label,delegate{CreateHere(ext);}));
        }
        menu.Items.Add(create);
        if(settings){
            var inbox=Menu("设为默认收件分区",delegate{Zones.ChangeInbox(idx);});
            menu.Opened+=delegate{
                inbox.IsEnabled=Zones.Inbox!=idx;
                inbox.Header=inbox.IsEnabled?"设为默认收件分区":"✓ 桌面新文件保存到此区";
            };
            menu.Items.Add(inbox);
            menu.Items.Add(Menu("整理空位",delegate{Zones.Pack(idx);}));
        }
        menu.Items.Add(new Separator());
    }
    void CreateHere(string ext){
        if(editing)return;
        bool folder=ext=="";
        string initial=ext=="*"?"新建文件":folder?"新建文件夹":"新建文档"+ext;
        var win=new Window{Title="新建"+DesktopCreator.Label(ext),Width=400,SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,ResizeMode=ResizeMode.NoResize,
            ShowInTaskbar=false,FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=14,Background=ColorOf("#F3F8F8")};
        var panel=new StackPanel{Margin=new Thickness(20)};win.Content=panel;
        panel.Children.Add(new TextBlock{Text="桌面  /  "+caption,FontSize=17,FontWeight=FontWeights.SemiBold});
        var name=new TextBox{Text=initial,Margin=new Thickness(0,12,0,8),Padding=new Thickness(8,6,8,6),MaxLength=240};
        panel.Children.Add(name);
        var info=new TextBlock{Text="实际保存在 "+Zones.desk,TextWrapping=TextWrapping.Wrap,Foreground=ColorOf("#486668"),FontSize=12};
        panel.Children.Add(info);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};
        var ok=new Button{IsDefault=true,Content="创建",Width=80,Height=32,Background=ColorOf("#08736C"),Foreground=Brushes.White};
        buttons.Children.Add(new Button{IsCancel=true,Content="取消",Width=80,Height=32,Margin=new Thickness(0,0,8,0)});
        buttons.Children.Add(ok);panel.Children.Add(buttons);
        string created=null;
        ok.Click+=delegate{
            try{created=DesktopCreator.Create(Zones.desk,name.Text,ext);win.DialogResult=true;}
            catch(Exception ex){info.Text=ex.Message;info.Foreground=ColorOf("#AD3A29");name.Focus();}
        };
        win.ContentRendered+=delegate{win.Activate();name.Focus();name.Select(0,initial.Length-(ext=="*"?0:ext.Length));};
        editing=true;
        try{win.ShowDialog();}finally{editing=false;}
        if(created!=null)Zones.CollectCreated(created,idx);
    }
}

static class DesktopCreator {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateDirectoryW(string path,IntPtr attributes);
    internal static string Label(string type){
        switch(type){
            case "":return "文件夹";
            case ".txt":return "文本文档";
            case ".md":return "Markdown 文档";
            case ".csv":return "CSV 表格";
            case ".docx":return "Word 文档";
            case ".xlsx":return "Excel 工作簿";
            case ".pptx":return "PowerPoint 演示文稿";
            default:return "其他空白文件（自定扩展名）";
        }
    }
    internal static string Create(string root,string input,string type){
        string name=input.Trim();
        if(name.Length==0 || name.EndsWith(".") || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
            System.Text.RegularExpressions.Regex.IsMatch(name,@"^(CON|NUL|AUX|PRN|LPT[0-9]|COM[0-9]) *(?:\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            throw new IOException("请使用有效名称，不要输入路径。");
        if(type!="*" && type!="" && !name.EndsWith(type,StringComparison.OrdinalIgnoreCase))name+=type;
        if(name.Equals("desktop.ini",StringComparison.OrdinalIgnoreCase))throw new IOException("请换一个文件名。");
        string path=Path.Combine(root,name);
        if(File.Exists(path)||Directory.Exists(path))throw new IOException("已经有同名项目，请换一个名称。");
        if(type==""){
            if(!CreateDirectoryW(path,IntPtr.Zero))throw new Win32Exception(Marshal.GetLastWin32Error());
        }else{
            byte[] content=Content(type);
            using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                file.Write(content,0,content.Length);
        }
        return path;
    }
    static byte[] Content(string type){
        if(type!=".docx" && type!=".xlsx" && type!=".pptx")return new byte[0];
        bool slides=type==".pptx";
        bool word=type==".docx";
        const string ns="http://schemas.openxmlformats.org/";
        const string rel=ns+"officeDocument/2006/relationships";
        const string mime="application/vnd.openxmlformats-officedocument.";
        using(var data=new MemoryStream()){
            using(var doc=Package.Open(data,FileMode.Create,FileAccess.ReadWrite)){
                Uri uri=new Uri(word?"/word/document.xml":slides?"/ppt/presentation.xml":"/xl/workbook.xml",UriKind.Relative);
                var main=doc.CreatePart(uri,mime+(word?"wordprocessingml.document":slides?"presentationml.presentation":"spreadsheetml.sheet")+".main+xml");
                doc.CreateRelationship(uri,TargetMode.Internal,rel+"/officeDocument");
                if(slides){
                    XNamespace p=ns+"presentationml/2006/main";
                    using(var s=main.GetStream())new XElement(p+"presentation",new XAttribute(XNamespace.Xmlns+"p",p),
                        new XElement(p+"sldSz",new XAttribute("cx",12192000),new XAttribute("cy",6858000)),
                        new XElement(p+"notesSz",new XAttribute("cx",6858000),new XAttribute("cy",9144000))).Save(s);
                }else if(word){
                    XNamespace w=ns+"wordprocessingml/2006/main";
                    using(var s=main.GetStream())new XElement(w+"document",new XAttribute(XNamespace.Xmlns+"w",w),
                        new XElement(w+"body",new XElement(w+"p"))).Save(s);
                }else{
                    XNamespace x=ns+"spreadsheetml/2006/main",r=rel;
                    var page=doc.CreatePart(new Uri("/xl/worksheets/sheet1.xml",UriKind.Relative),mime+"spreadsheetml.worksheet+xml");
                    main.CreateRelationship(new Uri("worksheets/sheet1.xml",UriKind.Relative),TargetMode.Internal,rel+"/worksheet","rId1");
                    using(var s=page.GetStream())new XElement(x+"worksheet",new XElement(x+"sheetData")).Save(s);
                    using(var s=main.GetStream())new XElement(x+"workbook",new XAttribute(XNamespace.Xmlns+"r",r),
                        new XElement(x+"sheets",new XElement(x+"sheet",new XAttribute("name","Sheet1"),
                        new XAttribute("sheetId",1),new XAttribute(r+"id","rId1")))).Save(s);
                }
            }
            return data.ToArray();
        }
    }
}

partial class Zones {
    internal static int Inbox=2;
    static HashSet<string> known;
    static readonly Dictionary<string,int> explicitTargets=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    static bool DesktopPath(string path){
        if(!Path.IsPathRooted(path))return false;
        string parent=Path.GetDirectoryName(path);
        return String.Equals(parent,desk,StringComparison.OrdinalIgnoreCase)||String.Equals(parent,common,StringComparison.OrdinalIgnoreCase);
    }
    static void ReadRouting(XElement doc){
        int choice;
        Inbox=Int32.TryParse((string)doc.Attribute("inbox"),out choice)&&choice>=0&&choice<4?choice:2;
        var seen=doc.Element("known");
        known=seen==null?null:new HashSet<string>(seen.Elements("item").Select(n=>(string)n.Attribute("path")),StringComparer.OrdinalIgnoreCase);
        ReadSpaces(doc);
    }
    static void SaveRouting(XElement doc){
        doc.SetAttributeValue("inbox",Inbox);
        if(known!=null)doc.Add(new XElement("known",known.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)
            .Select(x=>new XElement("item",new XAttribute("path",x)))));
        SaveSpaces(doc);
    }
    internal static void ChangeInbox(int id){
        int previous=Inbox;Inbox=id;
        if(!Save())Inbox=previous;
        foreach(var z in windows)z.UpdateCount();
    }
    internal static void CollectCreated(string path,int group){
        explicitTargets[path]=group;
        try{Load(false);}catch(Exception ex){dirty=true;MessageBox.Show("已在桌面创建，刷新时出错。\n"+ex.Message,"桌面分区");}
    }
    static void RouteEntries(List<Entry> all){
        found=all;
        if(windows.Count!=4)return;
        var current=new HashSet<string>(all.Select(e=>e.path).Where(DesktopPath),StringComparer.OrdinalIgnoreCase);
        var additions=current.Where(p=>explicitTargets.ContainsKey(p)||(known!=null && !known.Contains(p)))
            .OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
        bool changed=known==null || !known.SetEquals(current) || additions.Length>0;
        if(changed){
            if(known!=null)placed.RemoveAll(p=>known.Contains(p.Key) && !current.Contains(p.Key));
            foreach(string path in additions){
                int destination;
                if(!explicitTargets.TryGetValue(path,out destination))destination=Inbox;
                placed.RemoveAll(pair=>String.Equals(pair.Key,path,StringComparison.OrdinalIgnoreCase));
                placed.Insert(0,new KeyValuePair<string,int>(path,destination));
            }
            known=current;
        }
        RefreshEntries();
        if(additions.Length>0){
            foreach(int id in additions.Select(p=>explicitTargets.ContainsKey(p)?explicitTargets[p]:Inbox).Distinct()){
                if(!windows[id].IsFocusedView)windows[id].ShowFirst();
                else windows[id].scroll.ScrollToTop();
            }
            foreach(var path in additions)explicitTargets.Remove(path);
        }
        if(changed)Save();
    }
}
