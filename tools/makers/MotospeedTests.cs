using System;using System.Linq;using Hayen;
static class MotospeedTests{
 public static readonly Device[] Devices={new SimMotospeed().Device};
 static bool Cell(Core c,int percent,bool? on){return c.MsPower!=null&&c.MsPower.Percent==percent&&c.MsPower.Charging==on;}
 public static void Run(Action<string,bool> Ok){
  var x=new SimMotospeed();var c=MakerTests.Make(x);Ok("Motospeed X6: read",c.Info.Name=="Motospeed X6"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==0&&c.Base.Motion&&!c.Base.Hyper&&!c.Base.Snap&&c.Info.Max==26000&&!c.MsTrusted);
  Ok("Motospeed X6: request bytes, reading only",x.Log.Count>0&&x.Log.All(l=>l=="B3-06-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00"));
  var s=(byte[])x.State.Clone();s[3]=0x55;s[8]=0x80;s[9]=0x0C;s[16]=0xDA;MakerTests.Put(c,p=>{p.DPI=3200;p.Polling=8000;p.LOD=1;p.Motion=false;p.Hyper=true;p.Snap=true;return p;});Ok("Motospeed X6: written, other stages, scroll and esports mode kept",!c.Bad&&c.Base.DPI==3200&&c.Base.Polling==8000&&x.State.SequenceEqual(s));
  Ok("Motospeed X6: write bytes",x.Log.Contains("B5-40-FF-01-FF-90-01-80-0C-40-06-80-0C-90-65-04-00")&&x.Log.Contains("B5-42-02-02-01-01-00-02-02-00-00-00-00-00-00-00-00")&&x.Log.Contains("B5-41-FF-05-FF-7D-00-F4-01-E8-03-D0-07-A0-0F-40-1F"));
  foreach(int d in new[]{100,26000}){int v=d;MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Motospeed X6: "+d+" DPI",!c.Bad&&c.Base.DPI==d);}x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Motospeed X6: ignored change reported",c.Bad&&c.Base.DPI==26000);
  x=new SimMotospeed();x.State[16]|=0x20;c=MakerTests.Make(x);Ok("Motospeed X6: unknown option, switches not offered",c.Ms!=null&&c.Info.Lods==null&&c.Info.Toggles.Length==0);x=new SimMotospeed();x.State[14]=x.State[15]=0;c=MakerTests.Make(x);x.Log.Clear();MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Motospeed X6: an empty stage stops a DPI write",c.Bad&&x.Log.All(l=>l.StartsWith("B3")));
  x=new SimMotospeed{On=false};c=MakerTests.Make(x);Ok("Motospeed receiver: asleep",c.Ms==null&&c.Items[0].Asleep);x.On=true;c.Poll().Wait();Ok("Motospeed receiver: wakes up",c.Ms!=null);x=new SimMotospeed{Pid=0xFFF1};x.State[5]=7;c=MakerTests.Make(x);Ok("Motospeed X6: a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url!=null);
  x=new SimMotospeed();c=MakerTests.Make(x);Ok("Motospeed receiver: battery from the settings, nothing more asked",Cell(c,80,false)&&x.Log.All(l=>l.StartsWith("B3-06-00")));x.State[20]=0x80|45;Ok("Motospeed receiver: battery charging",Cell(MakerTests.Make(x),45,true));x.State[20]=0x7F;c=MakerTests.Make(x);Ok("Motospeed receiver: battery nonsense not shown",c.MsPower==null&&c.Base.DPI==800);c=MakerTests.Make(new SimMotospeed{Pid=0xFFF1});Ok("Motospeed on the cable: random level not shown",c.MsPower==null&&c.Base.DPI==800);
 }
}
