using System;using System.Linq;using Hayen;
static class RoyalKludgeTests{
 public static readonly Device[] Devices={new SimRoyalKludge().Device};
 public static void Run(Action<string,bool> Ok){
  VortexMouse.Pace=0;var x=new SimRoyalKludge();var c=MakerTests.Make(x);Ok("IGNIX F3 Pro: read",c.Info.Name=="VortexSeries IGNIX F3 Pro"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==0&&c.Base.Motion&&!c.Base.Hyper&&!c.Base.Snap&&c.Info.Max==40000&&c.Info.Safe);
  Ok("IGNIX F3 Pro: request bytes, reading only",x.Log[0]=="A0-0B-08-00-00-00-00-00"&&x.Log[1]=="A0-04-38-00-01-00-00-00"&&x.Log[2]=="A0-06-09-00-01-00-00-00"&&x.Log.All(l=>l.StartsWith("A0")));
  var old=(byte[])x.Sensor.Clone();MakerTests.Put(c,p=>{p.DPI=1600;p.Polling=500;p.LOD=1;p.Motion=false;p.Hyper=true;p.Snap=true;return p;});Ok("IGNIX F3 Pro: written",!c.Bad&&c.Base.DPI==1600&&x.Log.Contains("04-38-01-11-10-3F-20-00-1F-2F-3F-6F-9F-8F-00-00-00-00-00-00-00-01-00-00")&&x.Log.Contains("06-09-01-43-BC-00-00-00-00")&&x.Resets==0);
  Ok("IGNIX F3 Pro: other steps and colours untouched",Enumerable.Range(0,56).All(i=>x.Sensor[i]==old[i]||new[]{3,4,8,50,51}.Contains(i)));
  foreach(var t in new[]{new[]{50,0,0x20},new[]{26000,519,0x20},new[]{26100,260,0x21},new[]{40000,399,0x21}}){MakerTests.Put(c,p=>{p.DPI=t[0];return p;});Ok("IGNIX F3 Pro: DPI "+t[0],!c.Bad&&c.Base.DPI==t[0]&&(x.Sensor[8]|x.Sensor[16]<<8)==t[1]&&x.Sensor[6]==t[2]);}foreach(int hz in new[]{125,250,1000}){MakerTests.Put(c,p=>{p.Polling=hz;return p;});Ok("IGNIX F3 Pro: "+hz+" Hz, rate without cable kept",!c.Bad&&c.Base.Polling==hz&&x.Rate[3]>>4==4);}
  x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("IGNIX F3 Pro: ignored change reported",c.Bad&&c.Base.DPI==40000);
  x=new SimRoyalKludge{On=false};c=MakerTests.Make(x);Ok("IGNIX F3 Pro: silent",c.Ms==null);x.On=true;c.Scan().Wait();Ok("IGNIX F3 Pro: back",c.Ms!=null);
  c=MakerTests.Make(new SimRoyalKludge{Model=5});Ok("IGNIX F3 Pro: another model left alone",c.Ms==null&&c.Items.Count==1&&c.Items[0].Url==null);x=new SimRoyalKludge();x.Sensor[51]^=1;c=MakerTests.Make(x);Ok("IGNIX F3 Pro: wrong checksum not shown",c.Ms==null);x=new SimRoyalKludge();x.Sensor[24]=7;x.Seal();c=MakerTests.Make(x);Ok("IGNIX F3 Pro: nonsense not shown",c.Ms==null);
 }
}
