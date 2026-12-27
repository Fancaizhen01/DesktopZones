using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class TestFeatures {
    public static void Run(){
        var view=new SettingsView(new Prefs()){
            WindowStartupLocation=WindowStartupLocation.Manual,Left=-15000,Top=-15000,
            ShowInTaskbar=false,ShowActivated=false
        };
        view.Show();
        view.UpdateLayout();
        var p=view.Selection();
        if(p.Login||p.Wallpaper||p.TransparentBar||p.AutoHide||p.Recycle||p.Index||p.Steam)
            throw new Exception("unsafe default");
        if(!p.Panels||!p.Color||!p.Search||!p.Drag||!p.Hover)throw new Exception("default layout");
        if(Environment.GetCommandLineArgs().Contains("--preview")){
            var root=(FrameworkElement)view.Content;
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth*1.5),(int)Math.Ceiling(root.ActualHeight*1.5),144,144,PixelFormats.Pbgra32);
            bmp.Render(root);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create("docs/settings.png"))png.Save(file);
        }
        view.panels.IsChecked=false;
        if(view.colors.IsEnabled||view.trash.IsEnabled||!view.apps.IsEnabled)throw new Exception("search-only controls");
        view.panels.IsChecked=true;
        view.search.IsChecked=false;
        if(view.apps.IsEnabled||view.index.IsEnabled||!view.steam.IsEnabled)throw new Exception("panel-only controls");
        view.Close();
        if(File.Exists(Prefs.FileName))throw new Exception("cancel must not save");
        var fields=typeof(Prefs).GetFields(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public);
        int count=0;
        foreach(var f in fields){
            if(f.FieldType!=typeof(bool))continue;
            var before=new Prefs();
            f.SetValue(before,!(bool)f.GetValue(before));
            var selected=new SettingsView(before).Selection();
            selected.Save(Prefs.FileName);
            var after=Prefs.Read(Prefs.FileName);
            foreach(var key in fields)if(!Equals(key.GetValue(before),key.GetValue(after)))throw new Exception("option "+f.Name);
            count++;
        }
        if(count!=14)throw new Exception("option count");
        Console.WriteLine("Settings: {0} isolated toggles, defaults, cancel, dependencies and persistence OK",count);
    }
}
