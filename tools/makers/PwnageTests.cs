using System;using System.Linq;using Hayen;
static class PwnageTests{
 public static readonly Device[] Devices={new SimPwnage().Device};
 public static void Run(Action<string,bool> Ok){
  var x=new SimPwnage();var c=MakerTests.Make(x);Ok("Pwnage StormBreaker V2: read",c.Info.Name=="Pwnage StormBreaker V2"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==1&&c.Base.Motion&&!c.Base.Hyper&&!c.Base.Snap&&c.Info.Max==30000&&!c.MsTrusted);
  Ok("Pwnage: request bytes, reading only",x.Log[0]=="00-00-00-02-02-01-80-01-00-00-00-00-00-00-00-00-00-00-00-00-00"&&x.Log.All(l=>l[18]=='8'));
  MakerTests.Put(c,p=>{p.DPI=3200;p.Polling=8000;p.LOD=2;p.Motion=false;p.Hyper=true;p.Snap=true;return p;});Ok("Pwnage: written, other stages kept",!c.Bad&&c.Base.DPI==3200&&x.Stages.SequenceEqual(new byte[]{1,0x90,1,0x90,0x0C,0x80,0x0C,0x80,0x0C,0x80,6,0x40})&&x.Values[0]==0x80&&x.Values[2]==2&&x.Values[8]==2&&x.Values[9]==0&&x.Values[10]==1&&x.Values[4]==1&&x.Log.Contains("00-00-00-02-0E-01-01-01-03-01-90-01-90-0C-80-0C-80-0C-80-06-40"));
  foreach(int d in new[]{50,30000}){int v=d;MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Pwnage: "+d+" DPI",!c.Bad&&c.Base.DPI==d);}x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Pwnage: ignored change reported",c.Bad&&c.Base.DPI==30000);
  x=new SimPwnage{Pid=0x2006,On=false};c=MakerTests.Make(x);Ok("Pwnage Trinity CF: asleep",c.Ms==null&&c.Items[0].Asleep);x.On=true;c.Poll().Wait();Ok("Pwnage Trinity CF: wakes up",c.Ms!=null&&c.Info.Name=="Pwnage Trinity CF");
  x=new SimPwnage{Pid=0x2003};x.Values[8]=9;c=MakerTests.Make(x);Ok("Pwnage: a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url!=null);
  x=new SimPwnage();c=MakerTests.Make(x);Ok("Pwnage: battery",c.MsPower!=null&&c.MsPower.Percent==64&&c.MsPower.Charging==false&&x.Log.Contains("00-00-00-02-02-00-83-00-00-00-00-00-00-00-00-00-00-00-00-00-00"));c=MakerTests.Make(new SimPwnage{Pid=0x2003,Cell=100,Plug=1});Ok("Pwnage: charging",c.MsPower.Percent==100&&c.MsPower.Charging==true);c=MakerTests.Make(new SimPwnage{Plug=7});Ok("Pwnage: unknown charging code",c.MsPower.Percent==64&&c.MsPower.Charging==null);
  foreach(int v in new[]{0,200}){c=MakerTests.Make(new SimPwnage{Cell=v});Ok("Pwnage: battery "+v+" not shown, the rest is",c.MsPower==null&&c.Base.DPI==800);}
 }
}
