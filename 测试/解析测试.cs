using System;
using TeZheng;

class TestReader {
    static int total;
    static void Accept(string input, params string[] expected) {
        string reason;
        var rows=Source.Parse(input,out reason);
        if(rows==null || rows.Length*2!=expected.Length)
            throw new Exception("拆分失败  "+input+"  "+reason);
        for(int i=0;i<rows.Length;i++){
            if(rows[i].顺序!=i+1 || rows[i].特征!=expected[i*2] || rows[i].特征值!=expected[i*2+1])
                throw new Exception("字段值不一致  "+input);
        }
        total++;
    }
    static void Reject(string input) {
        string reason;
        if(Source.Parse(input,out reason)!=null || String.IsNullOrWhiteSpace(reason))
            throw new Exception("应保留原样  "+input);
        total++;
    }
    static void Main() {
        Accept("1. 名称：无缝管\r\n2. 规格：Φ48×10","名称","无缝管","规格","Φ48×10");
        Accept("名称:管件\n规格:DN150","名称","管件","规格","DN150");
        Accept("（１）名称：线槽\n（２）尺寸：200×100","名称","线槽","尺寸","200×100");
        Accept("1、名称:砂浆\n2、配合比:1:2.5","名称","砂浆","配合比","1:2.5");
        Accept("名称:管; 材质:碳钢","名称","管","材质","碳钢");
        Accept("1) 名称:管 2) 规格:DN80","名称","管","规格","DN80");
        Accept("1 名称：配管\n2 规格：φ60","名称","配管","规格","φ60");
        Accept("压力等级：1.6 MPa","压力等级","1.6 MPa");
        Reject(null);
        Reject(" ");
        Reject("没有分隔符的说明");
        Reject("1.名称：管道\n2.材质：");
        Reject("1.名称：阀门\n3.规格：DN80");
        Reject("名称:管件\n名称:阀门");
        Reject("名称：阀门 材质：不锈钢");
        Reject("1.名称：泵\n功率：18kW");
        Reject("：DN80");
        Reject("名称：阀门\n规格见图");
        Console.WriteLine("测试通过，共 "+total+" 项。");
    }
}
