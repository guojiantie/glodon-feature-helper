using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Reflection;
[assembly:AssemblyTitle("清单特征助手 · 直读版")]
[assembly:AssemblyDescription("本地运行 · 广联达预算计价 7 清单特征批量核对与填入")]
[assembly:AssemblyVersion("2.0.0.0")]
namespace TeZheng {
class Desk:Form {
    readonly Color navy=Color.FromArgb(24,46,72), teal=Color.FromArgb(0,116,108), gray=Color.FromArgb(82,105,121);
    Label status,coord,detail,count,project;
    RichTextBox history;
    NumericUpDown limit,delay;
    CheckBox readOnly;
    ProgressBar bar;
    System.Windows.Forms.Timer mouseTimer=new System.Windows.Forms.Timer(){Interval=15};
    bool held,running,hot,closeLater;
    bool localF6;
    readonly F6Key startKey=new F6Key();
    int capture;
    Binding points;
    CancellationTokenSource cancel;
    static string root=AppDomain.CurrentDomain.BaseDirectory;
    string runs=Path.Combine(root,"运行记录");
    Font F(float sz,bool bold){return new Font("Microsoft YaHei UI",sz,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Point);}
    Label L(string text,int x,int y,int w,int h,float font,Color c,bool bold) {
        var lbl=new Label(){Text=text,ForeColor=c,BackColor=Color.Transparent,Bounds=new Rectangle(x,y,w,h),Font=F(font,bold),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
        Controls.Add(lbl);lbl.BringToFront();return lbl;
    }
    void Rect(int y,int h,Color c){var r=new Panel(){Bounds=new Rectangle(0,y,760,h),BackColor=c};Controls.Add(r);r.SendToBack();}
    NumericUpDown N(int x,int w,int lo,int hi,int val,int step) {
        var n=new NumericUpDown(){Bounds=new Rectangle(x,199,w,32),Minimum=lo,Maximum=hi,Value=val,Increment=step,Font=F(10,false),TextAlign=HorizontalAlignment.Center};Controls.Add(n);n.BringToFront();return n;
    }
    void Hint(int x,string key,string caption,string desc) {
        var k=L(key,x,82,49,31,11,Color.White,true);k.TextAlign=ContentAlignment.MiddleCenter;k.BackColor=key=="F8"?Color.FromArgb(157,66,56):teal;
        L(caption,x+58,80,151,34,11,navy,true);
        L(desc,x,117,230,51,9.3f,gray,false);
    }
    public Desk() {
        Text="特征直读助手  |  就绪";
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(760,606);
        BackColor=Color.White;Font=F(10,false);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        Rect(0,64,navy);
        var h=L("清单特征助手",24,8,202,44,17,Color.White,true);h.BackColor=navy;
        var cap=L("直读版 2.0   /   广联达预算计价 7",397,13,336,36,10,Color.FromArgb(205,228,239),false);cap.TextAlign=ContentAlignment.MiddleRight;cap.BackColor=navy;
        Hint(24,"F5","记录两点","先点上方清单右侧留白\r\n再点下方特征表首行的行号");
        Hint(270,"F6","从当前行启动","直读项目特征，跳过分部与子目\r\n到达末条或指定数量后停止");
        Hint(516,"F8","中断","检查当前行后可重新定位\r\n工具不会自动保存工程");
        Rect(178,67,Color.FromArgb(237,245,247));
        readOnly=new CheckBox(){Text="只读检查",Bounds=new Rectangle(25,195,122,34),BackColor=Color.FromArgb(237,245,247),Font=F(10,true),ForeColor=navy,Checked=false};
        Controls.Add(readOnly); readOnly.BringToFront();
        L("本次条数",170,194,77,33,10,navy,false).BackColor=readOnly.BackColor;limit=N(251,82,0,999999,0,1);
        L("0 表示到末条",342,194,121,33,9,gray,false).BackColor=readOnly.BackColor;
        L("按键间隔",478,194,90,33,10,navy,false).BackColor=readOnly.BackColor;delay=N(566,91,140,1500,250,50);
        L("毫秒",667,194,65,33,9,gray,false).BackColor=readOnly.BackColor;
        status=L("请切换到广联达，然后按 F5",22,258,507,34,13,teal,true);
        count=L("已读 0 条",527,258,207,34,11,navy,true);count.TextAlign=ContentAlignment.MiddleRight;
        bar=new ProgressBar(){Bounds=new Rectangle(25,300,708,8),Maximum=100};Controls.Add(bar);
        detail=L("广联达保持最大化，展开所有分部，选中起始清单并打开「特征及内容」。",23,316,713,30,9.6f,navy,false);
        coord=L("尚未定位。运行中请勿操作鼠标、键盘或剪贴板。",23,346,714,27,9,gray,false);
        history=new RichTextBox(){BackColor=Color.FromArgb(244,247,250),ForeColor=navy,ReadOnly=true,DetectUrls=false,BorderStyle=BorderStyle.None,Bounds=new Rectangle(25,382,709,158),Font=F(9.5f,false),ScrollBars=RichTextBoxScrollBars.Vertical};
        Controls.Add(history);
        project=L("直接读取上方项目特征  ·  无需清单文件",23,550,385,38,10,gray,false);
        var recover=new Button(){Bounds=new Rectangle(410,550,140,36),Text="取回特征(&R)",BackColor=Color.White,ForeColor=teal,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,Font=F(10,true)};
        recover.FlatAppearance.BorderSize=1;recover.Click+=Restore;Controls.Add(recover);
        var folder=new Button(){Bounds=new Rectangle(561,550,172,36),Text="打开运行记录(&L)",BackColor=navy,ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,Font=F(10,true)};
        folder.FlatAppearance.BorderSize=0;folder.Click+=delegate{try{Directory.CreateDirectory(runs);Process.Start(runs);}catch(Exception x){MessageBox.Show(x.Message);}};
        Controls.Add(folder);
        mouseTimer.Tick+=Tick;Shown+=OnReady;
        Log("按 F5 后窗口会最小化。记录两点后，等一声提示再按 F6。");
        Log("默认核对并写入。首次使用可勾选「只读检查」，本次条数设为 3。");
        Log("对空白、无法完整拆分、已有不同手填值的清单，保留原样并记录原因。");
        readOnly.CheckedChanged+=delegate {detail.Text=readOnly.Checked?"只读检查会复制、切换和换行，不会修改特征。":"核对并写入模式。已与来源完全一致的清单会跳过。";};
    }
    void Restore(object sender,EventArgs e) {
        if(running||capture!=0)return;
        try {
            Directory.CreateDirectory(runs);
            using(var dlg=new OpenFileDialog()){
                dlg.Title="选择已备份的特征，仅放入剪贴板";
                dlg.InitialDirectory=runs;dlg.Multiselect=false;
                dlg.Filter="特征备份|*.新特征;*.原特征";
                if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                FileInfo f=new FileInfo(dlg.FileName);
                Check.That(f.Length<4000000 && (f.Extension==".新特征"||f.Extension==".原特征"),"请选择助手生成的特征文件");
                int n;
                Check.That(Int32.TryParse(Path.GetFileNameWithoutExtension(f.Name),out n)&&n>=1,"无法读出清单序号");
                string basefile=Path.Combine(f.DirectoryName,Path.GetFileNameWithoutExtension(f.Name)+".清单");
                Check.That(new FileInfo(basefile).Length<64000000,"清单记录超出本工具支持的长度");
                Item saved=Codec.Parse(File.ReadAllBytes(basefile));
                string reason;
                Entry src=Source.FromItem(saved,n,out reason);
                Check.That(src!=null,"原始清单无法解析 · "+reason);
                byte[] bytes=File.ReadAllBytes(f.FullName);
                var rows=Codec.Read(bytes);
                Check.That(f.Extension==".新特征"? Codec.Exact(rows,src.特征明细):Codec.Same(rows,saved.Rows),"备份与清单行不匹配");
                string info="本次第 "+n+" 条  "+saved.Code+"  "+saved.Name+"  行ID "+saved.Id+"  "+f.Extension.Substring(1)+" · "+rows.Count+" 行";
                if(MessageBox.Show(this,info+"\r\n\r\n将这一组复制到剪贴板？\r\n不会自动粘贴。请仅在对应清单的空白特征表内使用 Ctrl+V。","取回备份",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
                Check.That(Clip.Write(Handle,bytes,Clip.Seq),"剪贴板正被占用");
                Log("已复制至剪贴板  "+info);
                detail.Text="已复制。仅在这条清单的空白特征表中粘贴，请勿重复粘贴。";
            }
        }catch(Exception x){MessageBox.Show(this,x.Message,"无法取回特征");}
    }
    void OnReady(object o,EventArgs e) {
        int[] keys={116,117,119};
        foreach(int key in keys)if(!Win.RegisterHotKey(Handle,key,0x4000,(uint)key)){
            if(key==117) {
                localF6=true;
                Log("已启用窗口内 F6。定位完成后，仅在选定的广联达窗口接收启动键。");
                continue;
            }
            foreach(int k in keys)Win.UnregisterHotKey(Handle,k);
            status.Text="快捷键注册失败";detail.Text=((Keys)key).ToString()+" 已被其它程序占用，请关闭冲突程序后重新打开。";return;
        }
        hot=true;
        float scale=DeviceDpiScale();if(scale>1.07) {Scale(new SizeF(scale,scale));CenterToScreen();}
    }
    float DeviceDpiScale(){
        using(Graphics g=CreateGraphics()){var r=Screen.FromControl(this).WorkingArea;return (float)Math.Min(g.DpiX/96,Math.Min((r.Width-30.0)/Width,(r.Height-25.0)/Height));}
    }
    void Log(string s) {
        history.AppendText("  "+DateTime.Now.ToString("HH:mm:ss")+"    "+s+Environment.NewLine);
        history.SelectionStart=history.TextLength;history.ScrollToCaret();
    }
    void ShowMain(){WindowState=FormWindowState.Normal;Show();Activate();}
    void AbortCapture(string why) {
        startKey.Dispose();capture=0;points=null;mouseTimer.Stop();status.Text="定位已取消";detail.Text=why;
        coord.Text="请在最大化的广联达窗口按 F5 重新记录两点";Text="特征直读助手  |  重新定位";Log(why);ShowMain();
    }
    void Calibrate() {
        startKey.Dispose();points=new Binding();capture=1;held=Win.Down(1);
        status.Text="定位中";coord.Text="第 1 点 · 上方清单右侧留白";Text="特征直读助手  |  点击清单右侧留白";
        WindowState=FormWindowState.Minimized;mouseTimer.Start();
    }
    void Tick(object sender,EventArgs ev){
        try {
            bool down=Win.Down(1);if(held==down)return;held=down;
            if(!down||capture==0)return;
            IntPtr h=Win.GetForegroundWindow();Point cursor;Win.GetCursorPos(out cursor);
            if(capture==1) {
                points.Start(h,cursor);capture=2;SystemSounds.Asterisk.Play();Text="特征直读助手  |  点击下方特征首行行号";
            }else {
                points.Bind2(cursor);capture=0;mouseTimer.Stop();
                if(localF6)startKey.Enable(points.Root,Handle);
                SystemSounds.Exclamation.Play();
                coord.Text="清单 "+points.First+"    特征 "+points.Second+"    "+points.Title.Split(new[]{" - "},StringSplitOptions.None)[0];
                status.Text="定位完成，请在广联达按 F6";Text="特征直读助手  |  已定位，请按 F6";
                Log(coord.Text);
            }
        }catch(Exception ex){AbortCapture(ex.Message);}
    }
    protected override void WndProc(ref Message msg) {
        if((msg.Msg==0x312||msg.Msg==F6Key.StartMsg)&&hot) {
            int key=msg.WParam.ToInt32();
            if(key==119) {
                if(running&&cancel!=null){cancel.Cancel();status.Text="正在中断";}
                else if(capture!=0)AbortCapture("已按 F8 取消定位");
                else {ShowMain();status.Text=points==null?"请按 F5 定位":"已返回工具窗口，按 F5 可重录位置";}
            }
            if(!running&&key==116)Calibrate();
            if(!running&&key==117)BeginJob();
            return;
        }
        base.WndProc(ref msg);
    }
    void BeginJob() {
        if(capture!=0||points==null){AbortCapture("请按 F5 后依次点完两个位置，再按 F6。");return;}
        try{
            points.Validate();
            Check.That(!Win.Down(1),"请松开鼠标再按 F6");
            string dir=Path.Combine(runs,DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(dir);
            var writer=new StreamWriter(Path.Combine(dir,"核对日志.txt"),false,new UTF8Encoding(true)){AutoFlush=true};
            cancel=new CancellationTokenSource();
            running=true;readOnly.Enabled=delay.Enabled=limit.Enabled=false;
            var io=new DesktopPort {B=points,Handle=Handle,Delay=(int)delay.Value,Token=cancel.Token,Folder=dir};
            var engine=new Engine(io,delegate(string s){writer.WriteLine(DateTime.Now.ToString("HH:mm:ss")+"  "+s);BeginInvoke(new Action(()=>Log(s)));});
            engine.Preview=readOnly.Checked;
            engine.Limit=(int)limit.Value;
            engine.Progress=delegate(int n,int max){BeginInvoke(new Action(delegate{
                if(max>0)bar.Value=n;
                count.Text=max>0?n+" / "+max:"已读 "+n+" 条";
                Text="特征直读助手  |  "+count.Text+"  F8 中断";
            }));};
            count.Text="已读 0 条";bar.Value=0;
            bar.Maximum=engine.Limit>0?engine.Limit:100;
            bar.Style=engine.Limit>0?ProgressBarStyle.Continuous:ProgressBarStyle.Marquee;
            project.Text=points.Title.Split(new[]{" - "},StringSplitOptions.None)[0]+"  ·  项目特征直读";
            Text="特征直读助手  |  运行中，F8 中断";status.Text=engine.Preview?"正在只读检查":"正在核对并写入";
            bar.Value=0;WindowState=FormWindowState.Minimized;
            var thread=new Thread(delegate(){
                string result="任务完成",error="";
                try {
                    Thread.Sleep(165);io.Guard();engine.Run();
                }catch(OperationCanceledException){result="已按 F8 中断";}
                catch(Exception ex){result="已保护性停止";error=ex.Message;}
                if(engine.Pending!=null)error+=" 请先核对本次第 "+engine.Pending+" 条，备份在本次运行记录中。";
                string summary="读到 "+engine.Passed+" 条，"+(engine.Preview?"可填 "+(engine.Passed-engine.Correct-engine.Skipped):"写入 "+engine.Written)+" 条，已一致 "+engine.Correct+" 条，保留 "+engine.Skipped+" 条，跳过非清单 "+engine.Ignored+" 行";
                try {writer.WriteLine(result+"  "+summary+"  "+error);writer.Dispose();}catch{}
                BeginInvoke(new Action(delegate{
                    running=false;cancel.Dispose();cancel=null;readOnly.Enabled=delay.Enabled=limit.Enabled=true;
                    Text="特征直读助手  |  "+result;status.Text=result;detail.Text=summary;Log(result+"  "+summary);
                    bar.Style=ProgressBarStyle.Continuous;
                    if(engine.Limit==0)bar.Value=error==""&&engine.Finish!=null&&engine.Passed>0?100:0;
                    if(engine.Skipped>0)Log("请在核对日志中查找「保留原样」查看未填条目。");
                    if(error!="")Log(error);
                    if(engine.Pending!=null)Log("本条未完成核对。若刚剪切后为空，可在广联达撤销，或用「取回特征」取回 .新特征。");
                    if(engine.Written>0)Log("核对本次结果后，请在广联达自行保存。");
                    if(closeLater){Close();return;}
                    if(error!="")SystemSounds.Hand.Play();else SystemSounds.Exclamation.Play();
                    ShowMain();
                }));
            });thread.IsBackground=true;thread.SetApartmentState(ApartmentState.STA);thread.Start();
        }catch(Exception ex){running=false;status.Text="未能启动";detail.Text=ex.Message;Log(ex.Message);ShowMain();}
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(running){cancel.Cancel();e.Cancel=true;closeLater=true;return;}
        startKey.Dispose();mouseTimer.Stop();foreach(int k in new[]{116,117,119})Win.UnregisterHotKey(Handle,k);
        base.OnFormClosing(e);
    }
}
class Program {
    [STAThread] static void Main(string[] args){
        Win.SetProcessDPIAware();
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try {
            using(Mutex instance=new Mutex(false,@"Local\TeZhengOfflineSingle_20261214")){
            if(!instance.WaitOne(0)){MessageBox.Show("已有一个版本的助手正在运行。请先退出旧窗口，避免热键冲突。");return;}
            Application.Run(new Desk());}
        }catch(Exception ex){MessageBox.Show(ex.Message,"清单特征助手启动失败",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
}
}
