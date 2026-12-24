using System;using System.Linq;using Hayen;
static class DarmosharkTests{
 public static readonly Device[] Devices={new SimDarmoshark().Device,new SimDarmoshark{Pid=0x0808}.Device};
 static bool Cell(Core c,int level,bool? on){return c.MsPower!=null&&c.MsPower.Percent==level&&c.MsPower.Charging==on;} static bool Bare(Core c){return c.Ms!=null&&c.MsPower==null&&c.Base.DPI==800;}
 public static void Run(Action<string,bool> Ok){
  Func<string,string,string> line=(a,z)=>a+string.Concat(Enumerable.Repeat("-00",65-a.Split('-').Length-1))+"-"+z;
  var x=new SimDarmoshark();var c=MakerTests.Make(x);Ok("Darmoshark M5 V2: read",c.Info.Name=="Darmoshark M5 V2"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==1&&c.Base.Motion&&c.Base.Hyper&&!c.Base.Snap&&c.Info.Max==30000&&c.Info.Rates.Last()==8000&&!c.MsTrusted);
  Ok("Darmoshark M5 V2: request bytes, reading only",x.Log[0]==line("00-01-00-81-01","1E")&&x.Log[1]==line("00-44-00-81-01","DB")&&x.Log[2]==line("00-44-00-83-03","D7")&&x.Log.All(l=>l.Substring(12,2)=="01"||l.Substring(12,2)=="03"));
  var s=(byte[])x.Sensor.Clone();var t=(byte[])x.System.Clone();s[0]=1;s[1]=0;s[2]=0;s[7]=2;s[15]=s[17]=0x80;s[16]=s[18]=0x0C;t[4]=6;x.Log.Clear();MakerTests.Put(c,p=>{p.DPI=3200;p.Polling=8000;p.LOD=2;p.Snap=true;p.Hyper=false;p.Motion=false;return p;});
  Ok("Darmoshark M5 V2: written and saved, other stages, colours and power mode kept",!c.Bad&&c.Base.DPI==3200&&c.Base.Polling==8000&&x.Sensor.Length==54&&x.Sensor.SequenceEqual(s)&&x.System.SequenceEqual(t)&&x.Saved&&x.Log.Any(l=>l.StartsWith("00-44-00-BC-02-01-00-00-01-00-00-01-02-00-01-03-10-0E-10-0E-80-0C-80-0C")));
  foreach(int d in new[]{50,30000}){int v=d;MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Darmoshark M5 V2: "+d+" DPI",!c.Bad&&c.Base.DPI==d);}x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Darmoshark M5 V2: ignored change reported",c.Bad&&c.Base.DPI==30000);
  x=new SimDarmoshark();foreach(int z in new[]{0,1,2,3,4}){x.Plug=(byte)z;Ok("Darmoshark: battery, state "+z,Cell(MakerTests.Make(x),82,z>3?(bool?)null:z==1));}x.Cell=101;Ok("Darmoshark: nonsense battery is not shown, the rest is",Bare(MakerTests.Make(x))&&x.Log.All(l=>!l.StartsWith("00-41")));x=new SimDarmoshark{Pid=0x0808,Cell=72};Ok("Darmoshark: battery on the cable",Cell(MakerTests.Make(x),72,false));
  x=new SimDarmoshark{On=false};c=MakerTests.Make(x);Ok("Darmoshark receiver: asleep",c.Ms==null&&c.Items[0].Asleep);x.On=true;c.Poll().Wait();Ok("Darmoshark receiver: wakes up",c.Ms!=null);x=new SimDarmoshark{Mouse=0x0999};c=MakerTests.Make(x);Ok("Darmoshark receiver: unknown mouse is left alone",c.Ms==null&&c.Items[0].Url!=null&&x.Log.All(l=>l.StartsWith("00-01")));
  x=new SimDarmoshark{Pid=0x0819,Mouse=0x0819};c=MakerTests.Make(x);Ok("Darmoshark M2 Ultra: on its cable, not routed",c.Info.Name=="Darmoshark M2 Ultra"&&c.Info.Max==40000&&x.Log.All(l=>l[3]=='0'));x=new SimDarmoshark();x.Sensor[9]=4;c=MakerTests.Make(x);Ok("Darmoshark: a reply that makes no sense is not shown",c.Ms==null);
 }
}
