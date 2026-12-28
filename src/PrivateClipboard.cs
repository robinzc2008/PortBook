using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

// Set the exclusion format before any text, then record the sequence under the same lock.
// Clearing rechecks the sequence while holding the clipboard. Never read clipboard contents.
internal sealed class PrivateClipboard {
    [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
    [DllImport("user32.dll")] static extern IntPtr SetClipboardData(uint format,IntPtr handle);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags,UIntPtr size);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr memory);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr memory);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr memory);
    const uint UnicodeText=13;
    static void Write(uint format,string value){
        if(format==0)throw new InvalidOperationException();
        var chars=new char[value.Length+1];
        value.CopyTo(0,chars,0,value.Length);
        IntPtr handle=IntPtr.Zero;
        try{
            handle=GlobalAlloc(0x42,(UIntPtr)(chars.Length*2));
            if(handle==IntPtr.Zero)throw new OutOfMemoryException();
            var address=GlobalLock(handle);
            if(address==IntPtr.Zero)throw new InvalidOperationException();
            try{Marshal.Copy(chars,0,address,chars.Length);}finally{GlobalUnlock(handle);}
            if(SetClipboardData(format,handle)==IntPtr.Zero)throw new InvalidOperationException();
            handle=IntPtr.Zero; // Windows now owns this allocation.
        }finally{
            Array.Clear(chars,0,chars.Length);
            if(handle!=IntPtr.Zero){
                var ptr=GlobalLock(handle);
                if(ptr!=IntPtr.Zero){Marshal.Copy(chars,0,ptr,chars.Length);GlobalUnlock(handle);}
                GlobalFree(handle);
            }
        }
    }
    readonly DispatcherTimer timer=new DispatcherTimer();
    IntPtr owner;
    uint sequence;
    internal PrivateClipboard(){timer.Tick+=(s,a)=>Clear();}
    internal static bool Matches(uint expected,uint live,IntPtr original,IntPtr current){
        return expected!=0&&live==expected&&original!=IntPtr.Zero&&current==original;
    }
    internal void Copy(Window window,string value,int seconds){
        if(String.IsNullOrEmpty(value)||value.IndexOf('\0')>=0)throw new InvalidOperationException();
        var hwnd=new WindowInteropHelper(window).Handle;
        uint exclusion=RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
        if(hwnd==IntPtr.Zero||exclusion==0||!OpenClipboard(hwnd))throw new InvalidOperationException();
        try{
            if(!EmptyClipboard())throw new InvalidOperationException();
            timer.Stop();sequence=0;
            Write(exclusion,"1");
            Write(UnicodeText,value);
            owner=hwnd;sequence=GetClipboardSequenceNumber();
            if(sequence==0){EmptyClipboard();throw new InvalidOperationException();}
            timer.Interval=TimeSpan.FromSeconds(seconds);timer.Start();
        }finally{CloseClipboard();}
    }
    internal void Clear(){
        timer.Stop();
        if(sequence==0)return;
        bool retry=true;
        if(OpenClipboard(IntPtr.Zero)){
            try{
                retry=Matches(sequence,GetClipboardSequenceNumber(),owner,GetClipboardOwner())&&!EmptyClipboard();
            }finally{CloseClipboard();}
        }
        if(!retry){sequence=0;return;}
        timer.Interval=TimeSpan.FromSeconds(1);timer.Start();
    }
}
