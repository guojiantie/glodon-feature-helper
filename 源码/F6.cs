using System;
using System.Runtime.InteropServices;
namespace TeZheng {
// Only used when Windows will not register F6. Consume just the requested
// F6 press while the calibrated GCCP window owns the foreground.
sealed class F6Key : IDisposable {
    public const int StartMsg=0x8000+206;
    delegate IntPtr Fn(int n,IntPtr msg,IntPtr key);
    [DllImport("user32.dll", SetLastError=true)]static extern IntPtr SetWindowsHookEx(int code,Fn callback,IntPtr module,uint tid);
    [DllImport("user32.dll")]static extern bool UnhookWindowsHookEx(IntPtr handle);
    [DllImport("user32.dll")]static extern IntPtr CallNextHookEx(IntPtr h,int n,IntPtr m,IntPtr key);
    [DllImport("user32.dll")]static extern bool PostMessage(IntPtr target,int m,IntPtr w,IntPtr l);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr GetModuleHandle(string module);
    IntPtr h,root,window;
    Fn proc;
    bool pressed;
    public void Enable(IntPtr target,IntPtr owner){
        Dispose();root=target;window=owner;proc=Callback;
        h=SetWindowsHookEx(13,proc,GetModuleHandle(null),0);
        Check.That(h!=IntPtr.Zero,"当前无法启用窗口内 F6，请检查权限后重试");
    }
    IntPtr Callback(int n,IntPtr msg,IntPtr key) {
        if(n==0 && Marshal.ReadInt32(key)==117){
            int action=msg.ToInt32();
            if(pressed && (action==257 || action==261)){pressed=false;return new IntPtr(1);}
            if(action==256 && Win.GetForegroundWindow()==root && !Win.Down(16) && !Win.Down(17) && !Win.Down(18)){
                if(!pressed)PostMessage(window,StartMsg,(IntPtr)117,IntPtr.Zero);
                pressed=true;return new IntPtr(1);
            }
        }
        return CallNextHookEx(h,n,msg,key);
    }
    public void Dispose(){
        if(h!=IntPtr.Zero)UnhookWindowsHookEx(h);
        h=IntPtr.Zero;proc=null;pressed=false;root=window=IntPtr.Zero;
    }
}
}
