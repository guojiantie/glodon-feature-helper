using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TeZheng {
interface IPort {
    void Guard();
    void Wait(int ms);
    void Upper();
    void Lower();
    void Next();
    Packet Copy(bool empty);
    void SelectAll();
    Packet Cut();
    void Paste(byte[] data);
    void Backup(Entry e,Packet top,Packet old,byte[] replacement);
}
class ClipboardReadTimeout:TimeoutException {
    public ClipboardReadTimeout(string msg):base(msg){}
}
class Engine {
    readonly IPort port;
    public int Written,Correct,Passed,Ignored,Skipped,At;
    public string Finish;
    public string Pending;
    public bool Preview;
    public int Limit;
    public Action<string> Log;
    public Action<int,int> Progress;
    string project;
    public Engine(IPort p,Action<string> log){
        port=p;Log=log;
    }
    Item ParseRow(Packet pkt) {
        Check.That(pkt!=null && pkt.Type==Codec.Main,"未复制到单条清单，请检查定位点或按 Esc 退出单元格编辑");
        Item item=Codec.Parse(pkt.Bytes);
        if(project==null)project=item.Project;
        Check.That(item.Project==project,"工程或单位工程已变更");
        return item;
    }
    static bool Replaceable(Item a,Entry target) {
        // Only empty presets, or exact output rows accompanied by empty presets.
        var on=a.Rows.Where(r=>r.Output==true).ToList();
        return a.Rows.All(r=>String.IsNullOrWhiteSpace(r.Unit) &&
            (r.Output==true||String.IsNullOrWhiteSpace(r.Value))) &&
            (on.Count==0||Codec.Exact(on,target.特征明细));
    }
    // A timed-out read only retries the copy at the same position.
    Packet ReadChecked(string stage){
        for(int attempt=1;;attempt++) {
            port.Guard();
            try{return port.Copy(false);}
            catch(ClipboardReadTimeout ex) {
                if(attempt>=3)throw new InvalidDataException(stage+"：同一位置连续 3 次未读到有效数据，已停止。"+ex.Message);
                Log(stage+"  复制超时，保持当前位置重读 "+(attempt+1)+"/3");
            }
        }
    }
    Item ReadSame(Item a,Entry e) {
        Item b=ParseRow(ReadChecked("回读第 "+e.序号+" 条 "+a.Code));
        Check.That(b.Id==a.Id && b.Code==a.Code && b.Name==a.Name,
            "返回清单时选中行改变，未继续操作。请检查上方定位点");
        return b;
    }
    static bool Blank(Item a) {
        return a.Rows.Count==0 && String.IsNullOrWhiteSpace(a.Spec);
    }
    static bool Complete(Item a,Entry e) {
        return Codec.Exact(a.Rows,e.特征明细) && Source.Matches(a.Spec,e.特征明细);
    }
    static bool SafeEmpty(Item a,Entry e) {
        return a.Rows.Count==0 && (Blank(a)||Source.Matches(a.Spec,e.特征明细));
    }
    void ProbeEmpty() {
        Packet probe=port.Copy(true);
        Check.That(probe==null||(probe.Type==Codec.Spec && Codec.Read(probe.Bytes).Count==0),
            "下方特征表非空或焦点不符，未继续粘贴");
    }
    void PasteAndCheck(Entry e,Item a,byte[] data) {
        string tag="第 "+e.序号+" 条 "+a.Code;
        for(int attempt=1;attempt<=3;attempt++) {
            port.Guard();
            port.Paste(data);
            port.Upper();
            Item b=ReadSame(a,e);
            if(Complete(b,e))return;
            // Do not replay a paste on a partially populated or changed table.
            bool empty=SafeEmpty(b,e);
            bool rowsReady=Codec.Exact(b.Rows,e.特征明细);
            Check.That(empty||rowsReady,tag+" 粘贴后只读到 "+b.Rows.Count+" 行或内容不符，为避免重复已停止");
            Log(tag+(empty?" 粘贴后回读为空":" 特征已到，等待上方原文同步")+"，保持原位复核");
            for(int j=0;j<2;j++) {
                port.Wait((j==0?450:900)*attempt);
                Item check=ReadSame(a,e);
                if(Complete(check,e)) {Log(tag+" 延时回读已通过，无需补贴");return;}
                Check.That((empty && SafeEmpty(check,e) && check.Spec==b.Spec) ||
                           (rowsReady && Codec.Exact(check.Rows,e.特征明细)),
                           tag+" 等待期间内容改变，未重复粘贴");
            }
            Check.That(empty,tag+" 下方已写入，上方原文未同步，未重复粘贴");
            Check.That(attempt<3,tag+" 已尝试粘贴 3 次，仍为空。请检查下方定位点，先用广联达撤销或取回特征");
            port.Lower();
            ProbeEmpty();
            port.Guard();
            Log(tag+" 确认同一清单仍为空，补贴 "+attempt+"/2，不重复剪切");
        }
    }
    void Work(Entry e,Packet orig,Item a) {
        if(Codec.Exact(a.Rows,e.特征明细)) {
            Correct++;Log(e.序号+"  "+a.Code+"  "+a.Name+"  已一致，跳过");return;
        }
        if(!Replaceable(a,e)){
            Skip(a,"下方已有不同的值、单位或输出设置");return;
        }
        if(Preview)Log("第 "+e.序号+" 条  "+a.Code+"  "+a.Name+"  行ID "+a.Id+"  "+
            String.Join("  |  ",e.特征明细.Select(x=>x.特征+"＝"+x.特征值)));
        port.Lower();
        Packet old=null;
        if(a.Rows.Count>0){
            port.SelectAll();
            old=ReadChecked("读取第 "+e.序号+" 条下方特征");
            Check.That(old!=null && old.Type==Codec.Spec && Codec.Same(a.Rows,Codec.Read(old.Bytes)),
                "下方选区与当前清单不对应，未清空。请把第二点设在特征表第 1 行行号");
        }else ProbeEmpty();
        byte[] outData=Codec.ForRow(orig.Bytes,old,e);
        if(Preview) {
            port.Upper();
            Item b=ReadSame(a,e);
            Check.That(b.Spec==a.Spec && Codec.Same(a.Rows,b.Rows),"核对期间清单发生变化");
            Log(e.序号+"  "+a.Code+"  可填写    "+a.Rows.Count+" → "+e.特征明细.Length+" 行");
            return;
        }
        port.Backup(e,orig,old,outData);
        port.Guard();
        Pending=e.序号+"  "+a.Code;
        if(old!=null) {
            Packet cut=port.Cut();
            Check.That(cut!=null && cut.Type==Codec.Spec && Codec.Same(a.Rows,Codec.Read(cut.Bytes)),
                "剪切内容与核对结果不同，已停止。请检查当前条目");
            // Cutting the final row can remove keyboard focus from the feature grid.
            port.Lower();
        }
        PasteAndCheck(e,a,outData);
        Written++;Pending=null;
        Log(e.序号+"  "+a.Code+"  "+e.项目名称+"  行ID "+a.Id+"  已回读 "+e.特征明细.Length+" 行");
    }
    void Skip(Item a,string reason) {
        Skipped++;
        Log("保留原样  本次第 "+At+" 条  "+a.Code+"  "+a.Name+"  行ID "+a.Id+"  "+reason);
    }
    static string Tag(Packet p,Item a) {
        if(a!=null)return "row/"+a.Id;
        using(var sha=System.Security.Cryptography.SHA256.Create())
            return p.Type+"/"+Convert.ToBase64String(sha.ComputeHash(p.Bytes));
    }
    public void Run(){
        Log((Preview?"只读检查":"直读并写入")+"  从当前行开始  "+(Limit>0?"上限 "+Limit+" 条":"到末行"));
        var visited=new HashSet<int>();
        string prior=null;
        Item last=null;
        int confirmations=0,nonItems=0;
        port.Upper();
        while(true) {
            port.Guard();
            Packet p=ReadChecked("读取上方清单");
            Check.That(p!=null,"上方没有可读数据");
            Item a=Codec.Skip(p.Type)?null:ParseRow(p);
            string tag=Tag(p,a);
            if(prior==tag) {
                if(a!=null)Check.That(a.Code==last.Code&&a.Name==last.Name&&a.Project==last.Project,
                    "行标识相同但名称或编码变化，请检查当前工程");
                if(confirmations==0) {
                    // A delayed Down must settle before a second Down can be sent.
                    confirmations=1;port.Wait(550);continue;
                }
                if(confirmations==1) {
                    if(a!=null) {
                        string msg;
                        var prev=Source.FromItem(last,At,out msg);
                        Check.That((a.Spec==last.Spec && Codec.Same(a.Rows,last.Rows))||
                            (prev!=null&&Complete(a,prev)),"同一行的内容已改变，请检查当前清单");
                    }
                    confirmations=2;
                    port.Guard();port.Next();port.Wait(450);continue;
                }
                Finish=Passed==0?"没有读到可处理的清单，请检查分部是否展开":"连续向下仍在同一行，已自动停止";
                Log(Finish);return;
            }
            prior=tag;last=a;confirmations=0;
            if(a==null) {
                Check.That(++nonItems<=10000,"连续非清单行过多，请检查分部是否展开");
                Ignored++;Log("跳过  "+p.Type.Substring("MultiVersion_".Length));
            }else{
                Check.That(visited.Add(a.Id),"已回到处理过的清单，停止以免重复写入 · "+a.Code);
                At=Passed+1;nonItems=0;
                string reason;
                Entry e=Source.FromItem(a,At,out reason);
                if(e==null)Skip(a,reason);
                else Work(e,p,a);
                Passed++;
                if(Progress!=null)Progress(Passed,Limit);
                if(Limit>0 && Passed>=Limit){Finish="达到本次条数";Log(Finish);return;}
            }
            port.Guard();port.Next();
        }
    }
}
}
