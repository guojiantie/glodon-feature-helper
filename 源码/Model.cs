using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace TeZheng {
public class Line {
    public string 特征 { get;set; }
    public string 特征值 { get;set; }
    public int 顺序 { get;set; }
}
public class Entry {
    public int 序号 {get;set;}
    public string 项目编码 {get;set;}
    public string 项目名称 {get;set;}
    public string 项目特征原文 {get;set;}
    public Line[] 特征明细 {get;set;}
}
class Check {
    public static void That(bool b,string m) {if(!b) throw new InvalidDataException(m);}
}
static class Source {
    static readonly Regex Number = new Regex(@"^(?:[（(]\s*([0-9]{1,4})\s*[)）]|([0-9]{1,4})\s*[、．.。)）](?![0-9])|([0-9]{1,4})[ \t]+)\s*");
    static readonly Regex Inline = new Regex(@"[ \t]+(?=(?:[（(]\s*[0-9]{1,4}\s*[)）]|[0-9]{1,4}\s*[、．.。)）](?![0-9]))\s*(?:[^\s:：;；\r\n][^:：;；\r\n]{0,48})[:：])");
    static readonly Regex More = new Regex(@"[;；]\s*(?=(?:[（(]?\d{1,4}[)）.．、。]?\s*)?[^:：;；\s\d][^:：;；\r\n]{0,48}[:：])");
    static string Digit(string s) {
        return new string(s.Select(c=>c>='０'&&c<='９'?(char)(c-'０'+'0'):c).ToArray());
    }
    public static Line[] Parse(string text,out string reason) {
        reason=null;
        if(String.IsNullOrWhiteSpace(text)){reason="上方项目特征为空";return null;}
        if(text.Length>100000){reason="原文过长";return null;}
        var result=new List<Line>();
        var labels=new HashSet<string>(StringComparer.Ordinal);
        bool? numbered=null;
        foreach(string rawLine in text.Replace("\r\n","\n").Replace('\r','\n').Replace('\u2028','\n').Replace('\u2029','\n').Split('\n')) {
            string raw=rawLine.Trim();
            if(raw.Length==0)continue;
            if(raw.Length>12000){reason="单行过长";return null;}
            // Split only at explicit, recognizable field boundaries. Do not invent a field for free text.
            string markers=Digit(raw);
            var cuts=More.Matches(markers).Cast<Match>().Concat(Inline.Matches(markers).Cast<Match>())
                .OrderBy(m=>m.Index).ToList();
            var parts=new List<string>();int pos=0;
            foreach(var m in cuts){
                if(m.Index<pos)continue;
                parts.Add(raw.Substring(pos,m.Index-pos).Trim());
                pos=m.Index+m.Length;
            }
            parts.Add(raw.Substring(pos).Trim());
            foreach(string part in parts) {
                int n=result.Count+1;
                if(n>500){reason="特征超过 500 行";return null;}
                var prefix=Number.Match(Digit(part));
                if(numbered.HasValue && numbered.Value!=prefix.Success){reason="编号与无编号行混用";return null;}
                numbered=prefix.Success;
                if(prefix.Success) {
                    int k;
                    if(!Int32.TryParse(prefix.Groups[1].Value+prefix.Groups[2].Value+prefix.Groups[3].Value,out k)||k!=n){
                        reason="编号缺失、重复或不连续";return null;
                    }
                }
                string field=part.Substring(prefix.Length).Trim();
                int at=field.IndexOfAny(new char[]{':','：'});
                if(at<=0){reason="第 "+n+" 行缺少明确的特征名或冒号";return null;}
                string name=field.Substring(0,at).Trim(),value=field.Substring(at+1).Trim();
                if(name.Length==0||name.Length>120||value.Length==0||value.Length>8000||
                   name.IndexOfAny(new char[]{';','；','\t'})>=0||name.All(c=>!Char.IsLetter(c))||
                   field.Any(c=>Char.IsControl(c)&&c!='\t')){reason="第 "+n+" 行名称或特征值不完整";return null;}
                if(Regex.IsMatch(value,@"(?:\s+[^\s:：;；\d][^\s:：;；]{0,24}|[0-9]+[.、．)）][^\d\s:：;；][^:：;；\r\n]{0,24})[:：]")){
                    reason="第 "+n+" 行可能包含多个字段，分隔不清";return null;
                }
                if(!labels.Add(name)){reason="特征名重复 · "+name;return null;}
                result.Add(new Line{顺序=n,特征=name,特征值=value});
            }
        }
        if(result.Count==0){reason="没有可拆分的特征";return null;}
        return result.ToArray();
    }
    public static Entry FromItem(Item item,int n,out string reason) {
        reason=null;
        if(String.IsNullOrWhiteSpace(item.Code)||String.IsNullOrWhiteSpace(item.Name)){reason="编码或项目名称为空";return null;}
        Line[] rows=Parse(item.Spec,out reason);
        if(rows==null)return null;
        return new Entry {序号=n,项目编码=item.Code,项目名称=item.Name,项目特征原文=item.Spec,特征明细=rows};
    }
    public static bool Matches(string text,Line[] rows) {
        string reason;
        Line[] other=Parse(text,out reason);
        return other!=null && other.Length==rows.Length &&
            other.Select((x,i)=>x.特征==rows[i].特征 && x.特征值==rows[i].特征值).All(v=>v);
    }
}
class Feature {
    public int? Id,Owner,Lib;
    public string Name,Value,Unit;
    public bool? Output;
    public bool Matches(Line x) {return Output==true && x.特征==Name && x.特征值==Value;}
    public bool Same(Feature x) {
        return Name==x.Name && Id==x.Id && Value==x.Value && Lib==x.Lib && Unit==x.Unit && Output==x.Output;
    }
}
class Item {
    public int Id;
    public string Code,Name,Spec,Project;
    public List<Feature> Rows;
}
class Packet {
    public string Type;
    public byte[] Bytes;
    public Packet(string type,byte[] bytes){Type=type;Bytes=bytes;}
}
class Codec {
    public const string Main="MultiVersion_清单", Spec="MultiVersion_清单项目特征";
    public static bool Skip(string t) {
        return t=="MultiVersion_清单计价分部"||t=="MultiVersion_子目"||t=="MultiVersion_清单分部"||t=="MultiVersion_定额子目";
    }
    static byte[] block=Encoding.ASCII.GetBytes("_DATA_");
    static byte[] marker={0,255,255,255,255,12,5,2,0,168,3,0,0};
    public static byte[] Head(string name) {
        return new byte[]{1}.Concat(BitConverter.GetBytes(name.Length)).Concat(Encoding.Unicode.GetBytes(name)).Concat(marker).ToArray();
    }
    static int Find(byte[] d,byte[] key,int from) {
        for(int i=from;i<=d.Length-key.Length;i++) {
            if(d[i]!=key[0])continue;
            int j=1;while(j<key.Length && key[j]==d[i+j])j++;
            if(j==key.Length)return i;
        }
        throw new InvalidDataException("无法识别该版广联达的数据结构");
    }
    static int Start(byte[] d,string name) {
        byte[] k=Head(name);return Find(d,k,Find(d,block,0)+block.Length)+k.Length;
    }
    static bool Null(BinaryReader br) {
        byte b=br.ReadByte();Check.That(b==0||b==9,"字段类型不匹配");return b==9;
    }
    static int? Num(BinaryReader r){return Null(r)?(int?)null:r.ReadInt32();}
    static string Text(BinaryReader r){return Null(r)?null:Wide(r);}
    static string Wide(BinaryReader r) {
        int n=r.ReadInt32();Check.That(n>=0 && n<=1000000 && r.BaseStream.Length-r.BaseStream.Position>=2*n,"文本长度异常");
        return Encoding.Unicode.GetString(r.ReadBytes(2*n));
    }
    static bool? Bool(BinaryReader r) {
        if(Null(r))return null;byte b=r.ReadByte();Check.That(b<=1,"输出标志异常");return b==1;
    }
    static void PutText(BinaryWriter w,string s) {w.Write((byte)0);w.Write(s.Length);w.Write(Encoding.Unicode.GetBytes(s));}
    public static Item Parse(byte[] data) {
        using(var r=new BinaryReader(new MemoryStream(data))) {
            Item a=new Item();a.Project=Wide(r);
            Check.That(a.Project.StartsWith("工程文件=") && a.Project.Contains("RuntimeGUID="),"无法确认工程标识");
            r.BaseStream.Position=Start(data,"BQItem");
            Check.That(r.ReadInt32()==1&&r.ReadByte()==1,"请只选中一条清单");
            a.Id=Num(r).Value;
            for(int i=1;i<=12;i++) {if(i==7||i==12)Text(r);else Num(r);}
            a.Code=Text(r);a.Name=Text(r);a.Spec=Text(r);
            a.Rows=Read(data);
            Check.That(a.Rows.All(x=>x.Owner==a.Id),"清单和特征行关联不同");
            return a;
        }
    }
    public static List<Feature> Read(byte[] data) {
        int p,q;return Read(data,out p,out q);
    }
    static List<Feature> Read(byte[] b,out int start,out int end) {
        start=Start(b,"BQSpec");
        using(var r=new BinaryReader(new MemoryStream(b))) {
            r.BaseStream.Position=start;int n=r.ReadInt32();
            Check.That(n>=0 && n<=2000 && r.ReadByte()==1,"特征表头不匹配");
            var rows=new List<Feature>();
            for(int i=0;i<n;i++)rows.Add(new Feature{Id=Num(r),Owner=Num(r),Lib=Num(r),Name=Text(r),Value=Text(r),Unit=Text(r),Output=Bool(r)});
            end=(int)r.BaseStream.Position;
            byte[] k=Head("LMMDetail");
            Check.That(r.ReadBytes(k.Length).SequenceEqual(k),"特征表结束标志不匹配");return rows;
        }
    }
    public static string ProjectOf(byte[] bytes) {
        using(var r=new BinaryReader(new MemoryStream(bytes)))return Wide(r);
    }
    static readonly string[] tables={"GrossRateTempletDict","BQItemTitle","BQItem","NormItem","BQWorkScope","BQSpec","LMMDetail",
        "LockedLMMDetailDict","UnSumLMMDetailDict","ConvInfo","Resource","MixResLMMDetail","Option","Log","FormboardIndex",
        "BQNormItemCouple","ReduceItemRelation","VarDict"};
    // Build an empty feature packet from this one row's own schema and common tables.
    // Never carry over an item, quota, resource, or project identifier from a different job.
    static byte[] EmptyFrame(byte[] row) {
        int cursor=Find(row,block,0)+block.Length;
        var start=new int[tables.Length+1];
        var body=new int[tables.Length];
        for(int i=0;i<tables.Length;i++) {
            byte[] tag=Head(tables[i]);
            start[i]=Find(row,tag,cursor);
            cursor=body[i]=start[i]+tag.Length;
            Check.That(cursor+5<=row.Length && row[cursor+4]==1 && BitConverter.ToInt32(row,cursor)>=0,
                "当前版本的表结构不兼容，未修改");
        }
        start[tables.Length]=row.Length;
        using(var ms=new MemoryStream())
        using(var w=new BinaryWriter(ms)){
            w.Write(row,0,start[0]);
            for(int i=0;i<tables.Length;i++){
                if(i==0 || tables[i]=="Option" || tables[i]=="Log")
                    w.Write(row,start[i],start[i+1]-start[i]);
                else {
                    w.Write(row,start[i],body[i]-start[i]);
                    w.Write(0);w.Write((byte)1);
                }
            }
            w.Flush();return ms.ToArray();
        }
    }
    public static byte[] ForRow(byte[] row,Packet old,Entry target) {
        byte[] frame=old==null?EmptyFrame(row):old.Bytes;
        Check.That(ProjectOf(frame)==ProjectOf(row),"上下表的工程标识不一致，未剪切");
        return Build(frame,target.特征明细);
    }
    public static byte[] Build(byte[] sample,Line[] rows) {
        int pos,tail;Read(sample,out pos,out tail);
        using(var ms=new MemoryStream())
        using(var w=new BinaryWriter(ms)) {
            w.Write(sample,0,pos);w.Write(rows.Length);w.Write((byte)1);
            for(int i=0;i<rows.Length;i++) {
                w.Write((byte)0);w.Write(1657+i);w.Write((byte)9);w.Write((byte)9);
                PutText(w,rows[i].特征);PutText(w,rows[i].特征值);
                w.Write((byte)9);w.Write((byte)0);w.Write((byte)1);
            }
            w.Write(sample,tail,sample.Length-tail);w.Flush();byte[] result=ms.ToArray();
            Check.That(Exact(Read(result),rows),"生成后自检异常");return result;
        }
    }
    public static bool Exact(List<Feature> r,Line[] lines) {
        return r.Count==lines.Length && r.Select((x,i)=>x.Matches(lines[i])).All(b=>b);
    }
    public static bool Same(List<Feature> a,List<Feature> b) {
        return a.Count==b.Count && a.Select((x,i)=>x.Same(b[i])).All(x=>x);
    }
}
}
