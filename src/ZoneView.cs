using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Linq;
using Box=System.Drawing.Rectangle;

partial class Zone {
    // Focus changes only the drawing rectangle, never the persisted bounds.
    static Zone focused;
    static bool editing;
    double savedOffset;
    readonly Border zoomButton=new Border();
    readonly System.Windows.Shapes.Path zoomIcon=new System.Windows.Shapes.Path();
    readonly DispatcherTimer escapeTimer=new DispatcherTimer();
    bool escapeDown;
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
    internal bool IsFocusedView {get{return focused==this;}}
    bool FoldedView {get{return closed && !IsFocusedView;}}
    internal static void RestoreView(){if(focused!=null)focused.ToggleView();}
    static readonly Geometry enlarge=Geometry.Parse("M1,6 V1 H6 M10,1 H15 V6 M15,10 V15 H10 M6,15 H1 V10");
    static readonly Geometry reduce=Geometry.Parse("M1,6 H6 V1 M10,1 V6 H15 M15,10 H10 V15 M6,15 V10 H1");
    void AddViewButton(DockPanel line){
        title.TextTrimming=TextTrimming.CharacterEllipsis;
        title.ToolTip=caption+" · 右键可重命名";
        zoomButton.Width=32;zoomButton.Height=32;
        zoomButton.CornerRadius=new CornerRadius(7);
        zoomButton.Margin=new Thickness(0,0,6,0);
        zoomButton.Cursor=Cursors.Hand;zoomButton.Background=Brushes.Transparent;
        zoomIcon.Stroke=Brushes.White;zoomIcon.StrokeThickness=1.7;
        zoomIcon.StrokeLineJoin=PenLineJoin.Round;
        zoomIcon.Width=16;zoomIcon.Height=16;
        zoomButton.Child=zoomIcon;
        zoomButton.MouseEnter+=delegate{zoomButton.Background=ColorOf("#38FFFFFF");};
        zoomButton.MouseLeave+=delegate{zoomButton.Background=Brushes.Transparent;};
        zoomButton.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
            e.Handled=true;
            if(active==null && e.ClickCount==1)ToggleView();
        };
        DockPanel.SetDock(zoomButton,Dock.Right);line.Children.Add(zoomButton);
        escapeTimer.Interval=TimeSpan.FromMilliseconds(50);
        escapeTimer.Tick+=delegate{
            bool down=GetAsyncKeyState(27)<0;
            if(down && !escapeDown && !editing && active==null && IsFocusedView){
                var current=GetForegroundWindow();
                if(current==GetAncestor(Zones.host,2) || current==GetShellWindow() || current==Zones.host)
                    ToggleView();
            }
            escapeDown=down;
        };
    }
    void ViewMenu(ContextMenu menu){
        var zoom=Menu("放大查看",ToggleView);
        var fold=Menu("展开或收起此分区",delegate{Fold(!closed);});
        menu.Opened+=delegate{
            zoom.Header=IsFocusedView?"还原大小":"放大查看";
            fold.Header=FoldedView?"展开分区":"收起分区";
        };
        menu.Items.Add(zoom);
        menu.Items.Add(Menu("重命名分区…",PromptName));
        menu.Items.Add(fold);
        menu.Items.Add(new Separator());
    }
    void UpdateViewButton(){
        zoomIcon.Data=IsFocusedView?reduce:enlarge;
        zoomButton.ToolTip=IsFocusedView?"还原大小 (Esc)":"放大查看";
        System.Windows.Automation.AutomationProperties.SetName(zoomButton,(string)zoomButton.ToolTip);
        header.Cursor=IsFocusedView?Cursors.Arrow:Cursors.SizeAll;
        arrow.ToolTip=FoldedView?"展开":"收起";
    }
    void ToggleView(){
        if(active!=null)return;
        bool entering=!IsFocusedView;
        if(entering){
            RestoreView();
            savedOffset=scroll.VerticalOffset;
            focused=this;
            escapeDown=GetAsyncKeyState(27)<0;
            escapeTimer.Start();
        }else{
            escapeTimer.Stop();
            focused=null;
        }
        Zones.ArrangeViews();
        UpdateLayout();
        scroll.ScrollToVerticalOffset(entering?0:savedOffset);
        UpdateLayout();
    }
    Box DisplayBox(Box work){
        if(!IsFocusedView)return bounds;
        int top=Math.Min(Px(106),work.Height/5);
        int side=Math.Min(Px(32),work.Width/20);
        int w=Math.Min(work.Width-side*2,Math.Max(bounds.Width,Math.Min(Px(1300),(int)(work.Width*.82))));
        int available=work.Height-top-Math.Min(Px(24),work.Height/16);
        int h=Math.Min(available,Math.Max(bounds.Height,Math.Min(Px(800),(int)(work.Height*.80))));
        return new Box(work.Left+(work.Width-w)/2,work.Top+Math.Max(top,(work.Height-h)/2),w,h);
    }
    internal string Caption {get{return caption;}}
    void ApplyCaption(string value){
        caption=value;
        title.Text=value;
        title.ToolTip=value+" · 右键可重命名";
        Title="桌面分区 · "+value;
        Zones.Labels[idx]=value;
    }
    internal string Rename(string input){
        string value=(input??"").Trim();
        if(value.Length==0 || value.Length>24 || value.Any(Char.IsControl))return "请输入 1 到 24 个字符的单行名称。";
        if(Zones.Labels.Where((s,i)=>i!=idx).Any(s=>String.Equals(value,s,StringComparison.OrdinalIgnoreCase)))
            return "已有同名分区，请换一个名称。";
        if(value==caption)return null;
        string old=caption;
        ApplyCaption(value);
        if(Zones.Save())return null;
        ApplyCaption(old);
        return "无法保存，请稍后再试。";
    }
    void PromptName(){
        if(editing)return;
        var win=new Window{Title="重命名分区",Width=372,SizeToContent=SizeToContent.Height,
            FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=14,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,ResizeMode=ResizeMode.NoResize,
            ShowInTaskbar=false,Background=ColorOf("#F3F8F8")};
        var content=new StackPanel{Margin=new Thickness(22)};
        win.Content=content;
        content.Children.Add(new TextBlock{Text="分区名称",FontSize=17,FontWeight=FontWeights.SemiBold});
        var field=new TextBox{Text=caption,MaxLength=24,Margin=new Thickness(0,12,0,6),Padding=new Thickness(8,6,8,6)};
        content.Children.Add(field);
        var info=new TextBlock{Text="只修改分区标题，文件和文件夹名称保持不变。",TextWrapping=TextWrapping.Wrap,
            FontSize=12,Foreground=ColorOf("#496263")};
        content.Children.Add(info);
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};
        var cancel=new Button{Content="取消",Width=80,Height=32,IsCancel=true};
        var save=new Button{Content="保存",Width=80,Height=32,IsDefault=true,Margin=new Thickness(10,0,0,0),
            Background=ColorOf("#08736C"),Foreground=Brushes.White};
        row.Children.Add(cancel);row.Children.Add(save);content.Children.Add(row);
        save.Click+=delegate{
            string error=Rename(field.Text);
            if(error==null){win.DialogResult=true;return;}
            info.Foreground=ColorOf("#AE402D");info.Text=error;field.Focus();
        };
        win.ContentRendered+=delegate{win.Activate();field.Focus();field.SelectAll();};
        editing=true;
        try{win.ShowDialog();}finally{editing=false;}
    }
}
partial class Zones {
    internal static void ArrangeViews(){
        foreach(var z in windows)z.ArrangeZone();
    }
}
