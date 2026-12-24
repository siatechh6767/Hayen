using System;using System.Linq;using Hayen;
static class LeobogTests{
 public static readonly Device[] Devices={new SimLeobog().Device,new SimLeobog{Pid=0x0136}.Device};
 static bool Cell(Core c,int percent,bool? on){return c.MsPower!=null&&c.MsPower.Percent==percent&&c.MsPower.Charging==on;}
 public static void Run(Action<string,bool> Ok){
  LeobogMouse.Pace=0;foreach(var t in new[]{new{P=0x0138,M=0x22,N="LEOBOG GM3",S=true,Top=24000},new{P=0x0136,M=0x22,N="LEOBOG GM3",S=true,Top=24000},new{P=0x0138,M=0x26,N="Royal Kludge M30",S=false,Top=24000},new{P=0x0136,M=0x26,N="Royal Kludge M30",S=false,Top=24000},new{P=0x0138,M=0x2E,N="AULA SC380 Pro",S=false,Top=12000}}){
   var x=new SimLeobog{Pid=t.P,Model=t.M};string n=t.N+" "+t.P.ToString("x4")+": ";var c=MakerTests.Make(x);Ok(n+"read",c.Info!=null&&c.Info.Name==t.N&&c.Base.DPI==1600&&c.Base.Polling==1000&&c.Info.Safe==t.S&&c.Info.Max==t.Top);
   Ok(n+"reading only",x.Log[0]=="0D-05-01-01-00-06-00-00-00-00-00-00"&&x.Log.Contains("D6-44-00-01-00-90-01-00-00-00-00-00")&&!x.Log.Any(l=>l.Substring(3,2)=="04"));
   var old=(byte[])x.Block.Clone();MakerTests.Put(c,p=>{p.DPI=3000;p.Polling=500;return p;});Ok(n+"written, all else untouched",!c.Bad&&c.Base.DPI==3000&&c.Base.Polling==500&&x.Block[11]==29&&x.Block[31]==29&&x.Block[2]==0xA3&&Enumerable.Range(0,400).All(i=>x.Block[i]==old[i]||i==2||i==11||i==31));
   Ok(n+"write bytes",x.Log.Any(l=>l.Substring(3)=="04-00-01-00-90-01-64-F8-A3-34-00"));foreach(int v in new[]{100,t.Top}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok(n+"DPI "+v,!c.Bad&&c.Base.DPI==v&&(x.Block[11]|x.Block[12]<<8)==v/100-1);}
   x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok(n+"ignored change reported",c.Bad&&c.Base.DPI==t.Top);}
  var y=new SimLeobog{Awake=false};var k=MakerTests.Make(y);Ok("SinoWealth 520: asleep behind its receiver",k.Ms==null&&k.Items[0].Asleep);y.Awake=true;k.Poll().Wait();Ok("SinoWealth 520: wakes up",k.Ms!=null&&k.Base.DPI==1600);
  y=new SimLeobog{Model=0x30};k=MakerTests.Make(y);Ok("SinoWealth 520: unknown model left alone",k.Ms==null&&k.Items[0].Url!=null&&!y.Log.Any(l=>l.Substring(3,2)=="44"));y=new SimLeobog{Pid=0x0136,Model=0x2E};k=MakerTests.Make(y);Ok("SinoWealth 520: AULA on the cable left alone",k.Ms==null);
  y=new SimLeobog{BadSum=true};k=MakerTests.Make(y);Ok("SinoWealth 520: wrong checksum not shown",k.Ms==null);y=new SimLeobog();y.Block[3]=0x74;k=MakerTests.Make(y);Ok("SinoWealth 520: nonsense not shown",k.Ms==null&&k.Items[0].Url!=null);
  y=new SimLeobog();y.Block[31]=7;k=MakerTests.Make(y);MakerTests.Put(k,p=>{p.DPI=400;return p;});Ok("SinoWealth 520: different X and Y left alone",k.Bad&&y.Block[31]==7&&y.Block[11]==15);
  foreach(int m in new[]{0x22,0x2E}){y=new SimLeobog{Model=m};k=MakerTests.Make(y);string b="SinoWealth 520 "+m.ToString("x")+": battery ";Ok(b+"read after the settings",Cell(k,88,null)&&y.Log.Last()=="0C-09-01-01-00-01-00-00-00-00-00-00"&&y.Log[y.Log.Count-2].StartsWith("D6-44"));k=MakerTests.Make(new SimLeobog{Model=m,Cell=120});Ok(b+"nonsense not shown",k.MsPower==null&&k.Base.DPI==1600);y=new SimLeobog{Model=m,Cell=-1};y.Block[76]=41;k=MakerTests.Make(y);Ok(b+"unanswered",m==0x22?Cell(k,41,null):k.MsPower==null&&k.Base.DPI==1600);}
  foreach(var z in new[]{new SimLeobog{Pid=0x0136},new SimLeobog{Model=0x26}}){k=MakerTests.Make(z);Ok("SinoWealth 520: battery not asked, "+k.Info.Name+" "+z.Pid.ToString("x4"),k.MsPower==null&&k.Base.DPI==1600&&!z.Log.Any(l=>l.Substring(3,2)=="09"));}
 }
}
