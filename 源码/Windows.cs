using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Linq;

namespace TeZheng {
internal static class Win {
    [StructLayout(LayoutKind.Sequential)] internal struct Rect { public int left,top,right,bottom; }
    [StructLayout(LayoutKind.Sequential)] struct MI { public int x,y,data,flags,time;public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct KI { public ushort key,scan;public uint flags,time;public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit)] struct InputUnion { [FieldOffset(0)]public MI mouse;[FieldOffset(0)]public KI kb; }
    [StructLayout(LayoutKind.Sequential)] struct Input { public uint type;public InputUnion u; }
    [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr w,int id,uint mod,uint vk);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr w,int id);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] internal static extern bool ScreenToClient(IntPtr w,ref Point p);
    [DllImport("user32.dll")] internal static extern bool ClientToScreen(IntPtr w,ref Point p);
    [DllImport("user32.dll")] internal static extern bool GetClientRect(IntPtr w,out Rect r);
    [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] internal static extern IntPtr GetAncestor(IntPtr w,uint type);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr w,StringBuilder sb,int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint n,Input[] arr,int size);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    public static bool Down(int v) {return GetAsyncKeyState(v)<0;}
    public static string Title(IntPtr h) {var s=new StringBuilder(2048);GetWindowText(h,s,s.Capacity);return s.ToString();}
    public static bool Valid(IntPtr h) {
        if(h==IntPtr.Zero||!Title(h).Contains("广联达预算计价"))return false;
        uint pid;GetWindowThreadProcessId(h,out pid);
        using(var p=Process.GetProcessById((int)pid))return p.ProcessName.Equals("GYS64",StringComparison.OrdinalIgnoreCase);
    }
    public static Size Area(IntPtr h){Rect r;Check.That(GetClientRect(h,out r),"窗口已关闭");return new Size(r.right,r.bottom);}
    static Input K(int vk,bool up) {
        Input i=new Input();i.type=1;i.u.kb.key=(ushort)vk;i.u.kb.flags=(uint)((up?2:0)|(vk==40?1:0));return i;
    }
    static void Send(params Input[] a) {
        Check.That(SendInput((uint)a.Length,a,Marshal.SizeOf(typeof(Input)))==a.Length,"按键未送达，请检查两程序是否同权限运行");
    }
    public static void Key(int vk,bool ctrl) {
        if(ctrl)Send(K(17,false),K(vk,false),K(vk,true),K(17,true));else Send(K(vk,false),K(vk,true));
    }
    public static void Move(Point p){Check.That(SetCursorPos(p.X,p.Y),"定位光标失败");}
    public static void Click(){
        Input a=new Input(),b=new Input();a.u.mouse.flags=2;b.u.mouse.flags=4;Send(a,b);
    }
    public static bool Inside(IntPtr h,Point p){return GetAncestor(WindowFromPoint(p),2)==h;}
}
class Binding {
    public IntPtr Root;
    public string Title;
    public Point First,Second;
    public Size Size;
    public void Start(IntPtr h,Point cursor) {
        Check.That(Win.Valid(h),"请先切换到广联达预算计价工程窗口");
        Root=h;Title=Win.Title(h);Size=Win.Area(h);First=Relative(cursor);
    }
    public Point Relative(Point p) {
        Check.That(Win.Inside(Root,p) && Win.ScreenToClient(Root,ref p) && p.X>=0 && p.X<Size.Width && p.Y>=0 && p.Y<Size.Height,"请在同一工程窗口内取点");
        return p;
    }
    public void Bind2(Point cursor) {
        Validate();Second=Relative(cursor);
        Check.That(Second.Y>First.Y+35,"第二点需在清单点下方的特征表内");
    }
    public void Validate() {
        Check.That(Root!=IntPtr.Zero && Win.GetForegroundWindow()==Root,"广联达已失去焦点或弹出了对话框");
        Check.That(Win.Title(Root)==Title && Win.Area(Root)==Size,"窗口大小或工程已改变，请重新按 F5 定位");
    }
}
internal class Clip {
    [DllImport("user32.dll")] internal static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr h);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern uint EnumClipboardFormats(uint n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClipboardFormatName(uint fmt,StringBuilder sb,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
    [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint fmt);
    [DllImport("user32.dll")] static extern IntPtr SetClipboardData(uint fmt,IntPtr mem);
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags,UIntPtr size);
    [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr mem);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr mem);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr mem);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr mem);
    public static uint Seq {get{return GetClipboardSequenceNumber();}}
    public static Packet Read(){
        if(!OpenClipboard(IntPtr.Zero))return null;
        try {
            var s=new StringBuilder(512);
            for(uint n=EnumClipboardFormats(0);n!=0;n=EnumClipboardFormats(n)){
                s.Clear();if(GetClipboardFormatName(n,s,s.Capacity)==0)continue;
                string name=s.ToString();if(!name.StartsWith("MultiVersion_",StringComparison.Ordinal))continue;
                IntPtr h=GetClipboardData(n);
                if(h==IntPtr.Zero)return null;
                ulong len=GlobalSize(h).ToUInt64();
                bool summary=Codec.Skip(name)&&len>262144;
                Check.That(summary||len<=64000000,"复制区域过大，请只选中一条清单");
                if(len==0)return null;
                IntPtr a=GlobalLock(h); if(a==IntPtr.Zero)return null;
                try {
                    if(summary) {
                        // A division clipboard may contain all its descendants. Only its identity matters.
                        byte[] sample=new byte[262144+8];
                        Buffer.BlockCopy(BitConverter.GetBytes(len),0,sample,0,8);
                        Marshal.Copy(a,sample,8,196608);
                        Marshal.Copy(new IntPtr(a.ToInt64()+(long)len-65536),sample,196616,65536);
                        return new Packet(name,sample);
                    }
                    byte[] data=new byte[(int)len];Marshal.Copy(a,data,0,data.Length);return new Packet(name,data);
                }
                finally {GlobalUnlock(h);}
            }
            return null;
        } finally{CloseClipboard();}
    }
    public static bool Write(IntPtr owner,byte[] data,uint expected) {
        uint fmt=RegisterClipboardFormat(Codec.Spec);
        if(!OpenClipboard(owner))return false;
        IntPtr h=IntPtr.Zero;
        try {
            Check.That(expected==Seq,"剪贴板被其他程序更改");
            h=GlobalAlloc(0x42,(UIntPtr)(uint)data.Length);
            Check.That(h!=IntPtr.Zero,"无法分配剪贴板数据");
            IntPtr a=GlobalLock(h);
            Check.That(a!=IntPtr.Zero,"剪贴板内存不可用");
            try {Marshal.Copy(data,0,a,data.Length);}finally{GlobalUnlock(h);}
            Check.That(fmt!=0 && EmptyClipboard() && SetClipboardData(fmt,h)!=IntPtr.Zero,"无法发布特征，请检查剪贴板");
            h=IntPtr.Zero;return true;
        } finally {if(h!=IntPtr.Zero)GlobalFree(h);CloseClipboard();}
    }
}
class DesktopPort:IPort {
    public Binding B;public IntPtr Handle;
    public int Delay; public string Folder;
    public CancellationToken Token;
    uint lastRead;
    public void Guard() {
        Token.ThrowIfCancellationRequested();
        if(Win.Down(119))throw new OperationCanceledException();
        B.Validate();
        Check.That(!Win.Down(1) && !Win.Down(2) && !Win.Down(16) && !Win.Down(18) && !Win.Down(91) && !Win.Down(92),"检测到其他鼠标或组合键操作");
    }
    public void Wait(int ms){Pause(ms);}
    void Pause(int ms){
        if(Token.WaitHandle.WaitOne(ms))throw new OperationCanceledException();
        Guard();
    }
    void Click(Point p){
        Guard();
        Check.That(Win.ClientToScreen(B.Root,ref p) && Win.Inside(B.Root,p),"定位点被遮挡，已停止");
        Win.Move(p); Pause(38);
        Point q;Win.GetCursorPos(out q);
        Check.That(p==q && Win.Inside(B.Root,p),"光标移动或定位点被遮挡");
        Win.Click();Pause(Delay);
    }
    int misses;
    public void Upper(){Click(B.First);}
    public void Lower(){Click(B.Second);}
    public void Next(){Guard();Win.Key(40,false);Pause(Delay);}
    public void SelectAll(){Guard();Win.Key(65,true);Pause(Math.Max(60,Delay/2));}
    Packet Fetch(int key,bool allowEmpty) {
        Guard();
        if(key==67 && !allowEmpty && misses!=0) Pause(250*misses);
        uint prev=Clip.Seq;
        if(key==88)Check.That(lastRead==prev,"特征表核验后剪贴板有变动，已停止");
        Win.Key(key,true);
        var t=Stopwatch.StartNew();
        int waitMs=Math.Max(2400,Delay*6);
        if(key==67 && !allowEmpty)waitMs+=misses*1600;
        while(t.ElapsedMilliseconds<waitMs) {
            Pause(22);
            if(Clip.Seq==prev) {
                if(allowEmpty && t.ElapsedMilliseconds>Math.Max(450,Delay*3)){lastRead=prev;return null;}
                continue;
            }
            Packet p=Clip.Read();
            if(p!=null) {lastRead=Clip.Seq;Pause(45);Check.That(lastRead==Clip.Seq,"剪贴板变化，请勿同时复制其他内容");return p;}
        }
        if(key==67 && !allowEmpty) {
            misses++;
            throw new ClipboardReadTimeout(prev==Clip.Seq?"没有收到新复制的数据，请检查定位和前台窗口。":"剪贴板发生变化但没有有效格式，请检查当前选区。");
        }
        throw new InvalidDataException(key==88?"剪切结果未能确认，未重复剪切。":"未能识别空特征表的剪贴板状态。");
    }
    public Packet Copy(bool empty){Packet p=Fetch(67,empty);misses=0;return p;}
    public Packet Cut(){var p=Fetch(88,false);Pause(Math.Max(420,Delay));return p;}
    public void Paste(byte[] data){
        Guard();int attempts=0;
        while(!Clip.Write(Handle,data,lastRead)){Pause(25);Check.That(++attempts<30,"剪贴板被占用");}
        lastRead=Clip.Seq;
        Packet p=null;
        for(int i=0;i<16 && p==null;i++){
            if(i!=0)Pause(30);
            Check.That(lastRead==Clip.Seq,"剪贴板已改变，已停止");
            p=Clip.Read();
        }
        Check.That(p!=null && p.Type==Codec.Spec && p.Bytes.Length>=data.Length && p.Bytes.Take(data.Length).SequenceEqual(data),"待粘贴内容核验失败");
        Guard();Check.That(lastRead==Clip.Seq,"剪贴板已改变，已停止");Pause(80);Check.That(lastRead==Clip.Seq,"剪贴板已改变，已停止");
        Win.Key(86,true);Pause(Math.Max(650,Delay*2));
    }
    public void Backup(Entry e,Packet top,Packet old,byte[] replacement) {
        string folder=Path.Combine(Folder,"备份");
        Directory.CreateDirectory(folder);
        string f=Path.Combine(folder,e.序号.ToString("0000"));
        File.WriteAllBytes(f+".清单",top.Bytes);
        if(old!=null)File.WriteAllBytes(f+".原特征",old.Bytes);
        File.WriteAllBytes(f+".新特征",replacement);
    }
}
}
