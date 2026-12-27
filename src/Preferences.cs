using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Xml.Serialization;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

public sealed class Prefs {
#if TESTS
    public static readonly string Data=Path.Combine(Path.GetTempPath(),"DesktopZonesTests-"+Guid.NewGuid().ToString("N"));
#else
    public static readonly string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DesktopZones");
#endif
    internal static readonly string FileName=Path.Combine(Data,"preferences.xml");
    internal static Prefs Current=new Prefs();
    public bool Panels=true, Color=true, Hover=true, Drag=true, SystemLinks=true, Recycle, Steam;
    public bool Search=true, Apps=true, Index;
    public bool Login, AutoHide, TransparentBar, Wallpaper;
    public string WallpaperPath="";
    public static Prefs Read(string path){
        if(!File.Exists(path))return new Prefs();
        using(var file=File.OpenRead(path))return (Prefs)new XmlSerializer(typeof(Prefs)).Deserialize(file);
    }
    public void Save(string path){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+".tmp";
        using(var file=File.Create(temp))new XmlSerializer(typeof(Prefs)).Serialize(file,this);
        if(File.Exists(path))File.Replace(temp,path,path+".bak");
        else File.Move(temp,path);
    }
    internal void Commit(){
        if(Wallpaper && !Integrations.ValidPlayer(WallpaperPath))
            throw new IOException("请选择已安装的 wallpaper32.exe 或 wallpaper64.exe。");
        string previous=Integrations.LoginEntry();
        bool change=Login!=Current.Login || (Login && previous!=Integrations.Command);
        if(change)Integrations.SetLogin(Login?Integrations.Command:null);
        try{Save(FileName);}
        catch{if(change)Integrations.SetLogin(previous);throw;}
    }
}

static class Integrations {
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name="DesktopZones.Public";
    internal static string Command{get{return "\""+Forms.Application.ExecutablePath+"\" --login";}}
    internal static string LoginEntry(){
        using(var key=Registry.CurrentUser.OpenSubKey(Key))return key==null?null:key.GetValue(Name) as string;
    }
    internal static void SetLogin(string command){
        using(var key=Registry.CurrentUser.CreateSubKey(Key)){
            if(command==null)key.DeleteValue(Name,false);
            else key.SetValue(Name,command,RegistryValueKind.String);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BarData {
        public uint size;
        public IntPtr hwnd;
        public uint callback,edge;
        public int left,top,right,bottom;
        public IntPtr state;
    }
    [DllImport("shell32.dll")]static extern UIntPtr SHAppBarMessage(uint message,ref BarData data);
    static bool changed;
    static uint Bar(uint message,uint state){
        var data=new BarData{size=(uint)Marshal.SizeOf(typeof(BarData)),state=(IntPtr)state};
        return SHAppBarMessage(message,ref data).ToUInt32();
    }
    internal static void Restore(){
        if(!changed)return;
        changed=false;
        uint current=Bar(4,0);
        if((current&1)!=0)Bar(10,current&~1u);
    }
    internal static bool ValidPlayer(string path){
        return !String.IsNullOrWhiteSpace(path) && Path.IsPathRooted(path) && !path.StartsWith(@"\\")
            && (String.Equals(Path.GetFileName(path),"wallpaper32.exe",StringComparison.OrdinalIgnoreCase)
            || String.Equals(Path.GetFileName(path),"wallpaper64.exe",StringComparison.OrdinalIgnoreCase)) && File.Exists(path);
    }
    static bool Running(string name){
        using(var own=Process.GetCurrentProcess()){
            foreach(var p in Process.GetProcessesByName(name)){
                using(p)if(p.SessionId==own.SessionId)return true;
            }
        }
        return false;
    }
    internal static void Apply(Prefs p,Forms.NotifyIcon tray){
        if(p.AutoHide){
            uint previous=Bar(4,0);
            if((previous&1)==0){Bar(10,previous|1);changed=(Bar(4,0)&1)!=0;}
        }
        if(p.TransparentBar)try{
            if(!Running("TranslucentTB"))
                Process.Start(new ProcessStartInfo("shell:AppsFolder\\28017CharlesMilette.TranslucentTB_v826wp6bftszj!TranslucentTB"){UseShellExecute=true});
        }catch(Exception){tray.ShowBalloonTip(5000,"DesktopZones","请确认已安装 Microsoft Store 版 TranslucentTB。",Forms.ToolTipIcon.Warning);}
        if(p.Wallpaper)try{
            if(!ValidPlayer(p.WallpaperPath))throw new FileNotFoundException();
            if(!Running("wallpaper32")&&!Running("wallpaper64"))
                Process.Start(new ProcessStartInfo(p.WallpaperPath,"-silent"){WorkingDirectory=Path.GetDirectoryName(p.WallpaperPath),UseShellExecute=false});
        }catch(Exception){tray.ShowBalloonTip(5000,"DesktopZones","无法启动 Wallpaper Engine，请重新选择程序。",Forms.ToolTipIcon.Warning);}
    }
}
