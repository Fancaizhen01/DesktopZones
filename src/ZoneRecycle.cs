using System;
using System.IO;
using System.Windows;
using System.Runtime.InteropServices;

public static class ZoneRecycle {
    internal static bool CanOffer(string path) {
        if(String.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path)||path.StartsWith(@"\\"))return false;
        string parent=Path.GetDirectoryName(Path.GetFullPath(path));
        return string.Equals(parent,Zones.desk,StringComparison.OrdinalIgnoreCase)
            || string.Equals(parent,Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),StringComparison.OrdinalIgnoreCase);
    }
    internal static void Confirm(string path){
        if(!Prefs.Current.Recycle||!CanOffer(path))return;
        try{
            var attr=File.GetAttributes(path);
            var created=File.GetCreationTimeUtc(path);
            bool folder=(attr&FileAttributes.Directory)!=0;
            string note=folder?"该文件夹和里面的所有内容都会移入回收站。":
                (path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)||path.EndsWith(".url",StringComparison.OrdinalIgnoreCase))?
                "只移除这个快捷方式，目标程序和文件仍会保留。":"将移除磁盘上的这个文件。";
            if(MessageBox.Show("确定要移到回收站吗？\n\n"+path+"\n\n"+note,"桌面分区 · 删除确认",MessageBoxButton.YesNo,
                MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            if(created!=File.GetCreationTimeUtc(path)||attr!=File.GetAttributes(path))throw new IOException("项目已变化，请刷新分区后重试。");
            Recycle(path);
        }catch(Exception e){MessageBox.Show("无法移入回收站，未尝试永久删除。\n"+e.Message,"桌面分区");}
    }

    [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperation {
        void Advise(IntPtr sink,out uint cookie);void Unadvise(uint cookie);
        void SetOperationFlags(uint flags);
        void SetProgressMessage(IntPtr s);void SetProgressDialog(IntPtr p);void SetProperties(IntPtr p);
        void SetOwnerWindow(IntPtr h);void ApplyPropertiesToItem(IntPtr p);void ApplyPropertiesToItems(IntPtr p);
        void RenameItem(IntPtr i,IntPtr s,IntPtr sink);void RenameItems(IntPtr i,IntPtr s);
        void MoveItem(IntPtr i,IntPtr d,IntPtr s,IntPtr sink);void MoveItems(IntPtr items,IntPtr d);
        void CopyItem(IntPtr i,IntPtr d,IntPtr s,IntPtr sink);void CopyItems(IntPtr items,IntPtr d);
        void DeleteItem(IntPtr item,[MarshalAs(UnmanagedType.Interface)] IGuard sink);
        void DeleteItems(IntPtr items);void NewItem(IntPtr d,uint attr,IntPtr s,IntPtr t,IntPtr sink);
        void PerformOperations();
        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool value);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern void SHCreateItemFromParsingName(string path,IntPtr ctx,ref Guid iid,out IntPtr item);

    internal static void Recycle(string path) {
        if(new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed)throw new IOException("此位置不支持本地回收站。");
        Guid iid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
        var op=(IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));
        IntPtr item=IntPtr.Zero;
        try{
            SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out item);
            // FOFX_RECYCLEONDELETE, FOF_ALLOWUNDO, FOF_WANTNUKEWARNING, FOF_SILENT,
            // FOF_NOERRORUI, FOF_NOCONFIRMATION. The UI has already obtained explicit confirmation.
            op.SetOperationFlags(0x80000|0x40|0x4000|0x4|0x400|0x10);
            var guard=new Guard();
            op.DeleteItem(item,guard);
            op.PerformOperations();
            bool aborted;op.GetAnyOperationsAborted(out aborted);
            if(aborted || !guard.done)throw new IOException("回收站操作没有完成。");
        }finally{
            if(item!=IntPtr.Zero)Marshal.Release(item);
            Marshal.FinalReleaseComObject(op);
        }
    }
    [ComVisible(true),Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IGuard {
        void StartOperations(); void FinishOperations(int hr);
        void PreRenameItem(uint f,IntPtr a,IntPtr b);void PostRenameItem(uint f,IntPtr a,IntPtr b,int hr,IntPtr c);
        void PreMoveItem(uint f,IntPtr a,IntPtr b,IntPtr c);void PostMoveItem(uint f,IntPtr a,IntPtr b,IntPtr c,int hr,IntPtr d);
        void PreCopyItem(uint f,IntPtr a,IntPtr b,IntPtr c);void PostCopyItem(uint f,IntPtr a,IntPtr b,IntPtr c,int hr,IntPtr d);
        [PreserveSig]int PreDeleteItem(uint flags,IntPtr item);
        void PostDeleteItem(uint flags,IntPtr item,int hr,IntPtr target);
        void PreNewItem(uint f,IntPtr a,IntPtr b);void PostNewItem(uint f,IntPtr a,IntPtr b,IntPtr c,uint attr,int hr,IntPtr d);
        void UpdateProgress(uint total,uint current);void ResetTimer();void PauseTimer();void ResumeTimer();
    }
    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    public sealed class Guard:IGuard {
        public bool done;
        public void StartOperations(){} public void FinishOperations(int hr){}
        public void PreRenameItem(uint f,IntPtr a,IntPtr b){} public void PostRenameItem(uint f,IntPtr a,IntPtr b,int hr,IntPtr c){}
        public void PreMoveItem(uint f,IntPtr a,IntPtr b,IntPtr c){} public void PostMoveItem(uint f,IntPtr a,IntPtr b,IntPtr c,int hr,IntPtr d){}
        public void PreCopyItem(uint f,IntPtr a,IntPtr b,IntPtr c){} public void PostCopyItem(uint f,IntPtr a,IntPtr b,IntPtr c,int hr,IntPtr d){}
        // Veto operations without the shell's TSF_DELETE_RECYCLE_IF_POSSIBLE flag.
        public int PreDeleteItem(uint flags,IntPtr item){return (flags&0x80)!=0 ? 0 : unchecked((int)0x80004004);}
        public void PostDeleteItem(uint flags,IntPtr item,int hr,IntPtr target){done=hr>=0;}
        public void PreNewItem(uint f,IntPtr a,IntPtr b){}public void PostNewItem(uint f,IntPtr a,IntPtr b,IntPtr c,uint attr,int hr,IntPtr d){}
        public void UpdateProgress(uint total,uint current){} public void ResetTimer(){}public void PauseTimer(){}public void ResumeTimer(){}
    }
}
