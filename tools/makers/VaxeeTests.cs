using System;using System.Linq;using Hayen;
static class VaxeeTests{
 public static readonly Device[] Devices={new SimVaxee().Device,new SimVaxee{Pid=0x2002}.Device};
 public static void Run(Action<string,bool> Ok){int pace=MouseSession.Pace;MouseSession.Pace=0;try{
  var s=new SimVaxee();var c=MakerTests.Make(s);Ok("Vaxee XE: read",c.Info.Name=="VAXEE XE Wireless"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==0&&c.Info.Rates.SequenceEqual(new[]{500,1000})&&!c.MsTrusted);
  Ok("Vaxee XE: request bytes, reading only",s.Log[0]=="0E-A5-0A-01-02-00-00-00-00"&&s.Log.Contains("0E-A5-04-01-03-02-00-00-00")&&s.Log.All(l=>l.Substring(9,2)=="01"));s.Log.Clear();
  MakerTests.Put(c,p=>{p.DPI=1650;p.Polling=500;p.LOD=1;return p;});Ok("Vaxee XE: written, other stages kept",!c.Bad&&s.Dpis.SequenceEqual(new[]{400,1650,1600,3200})&&s.Live==1650&&s.Rate==1&&s.Lod==2);
  Ok("Vaxee XE: write bytes",s.Log.Where(l=>l.Substring(9,2)=="02").SequenceEqual(new[]{"0E-A5-04-02-03-02-72-06-00","0E-A5-02-02-01-02-00-00-00","0E-A5-07-02-01-01-00-00-00","0E-A5-09-02-01-02-00-00-00"}));
  foreach(int v in new[]{100,26000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Vaxee XE: "+v+" DPI",!c.Bad&&s.Live==v);}s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Vaxee XE: ignored change reported",c.Bad&&c.Base.DPI==26000);
  s=new SimVaxee{Pid=0x2002,Model=0x1014,On=false};c=MakerTests.Make(s);Ok("Vaxee receiver: asleep",c.Ms==null&&c.Items[0].Asleep);s.On=true;c.Poll().Wait();Ok("Vaxee receiver: wakes, up to 4000 Hz",c.Info.Name=="VAXEE NP-01S V3 Wireless"&&c.Info.Rates.Last()==4000);MakerTests.Put(c,p=>{p.Polling=4000;return p;});Ok("Vaxee receiver: 4000 Hz",!c.Bad&&s.Rate==4);
  Ok("Vaxee receiver: standard mode stops at 1000 Hz",MakerTests.Make(new SimVaxee{Pid=0x1002,Mode=2}).Info.Rates.Last()==1000);s=new SimVaxee();s.Dpis[1]=0;c=MakerTests.Make(s);Ok("Vaxee: a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url!=null);c=MakerTests.Make(new SimVaxee{Model=0x7777});Ok("Vaxee: unknown model left alone",c.Ms==null&&c.Items[0].Url!=null);
  s=new SimVaxee();c=MakerTests.Make(s);Ok("Vaxee: battery",Power.Of(80,false).Same(c.MsPower)&&s.Log.Contains("0E-A5-0B-01-01-00-00-00-00")&&s.Log.Contains("0E-A5-10-01-01-00-00-00-00"));Func<int,int,Power> cell=(v,on)=>{var k=MakerTests.Make(new SimVaxee{Pid=0x1002,Cell=v,Plug=on});return k.Base.DPI!=800?new Power():k.MsPower;};
  Ok("Vaxee: charging, or not said",Power.Of(100,true).Same(cell(20,1))&&Power.Of(5).Same(cell(1,-1))&&Power.Of(5).Same(cell(1,4)));Ok("Vaxee: battery nonsense not shown, the rest is",cell(21,0)==null&&cell(255,0)==null&&cell(0,0)==null);
 }finally{MouseSession.Pace=pace;}}
}
