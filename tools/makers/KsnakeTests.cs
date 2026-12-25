using System;using System.Linq;using Hayen;
static class KsnakeTests{
 public static readonly Device[] Devices={new SimKsnake().Device,new SimKsnake{Vid=0xA8A4}.Device};
 static bool Cell(Core c,int percent,bool? on){return c.MsPower!=null&&c.MsPower.Percent==percent&&c.MsPower.Charging==on;}
 public static void Run(Action<string,bool> Ok){
  KsnakeMouse.Pace=0;var x=new SimKsnake();var c=MakerTests.Make(x);Ok("K-snake X11: read, first question lost",c.Info.Name=="K-snake X11"&&c.Base.DPI==1600&&c.Base.Polling==1000&&c.Base.LOD==0&&c.Info.Safe);
  Ok("K-snake X11: request bytes, reading only",x.Log[0]=="55-0E-A5-0B-2F-01-01-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00"&&x.Log.All(l=>l.StartsWith("55-0E")||l.StartsWith("55-30")));
  var old=(byte[])x.Reply.Clone();MakerTests.Put(c,p=>{p.DPI=2400;p.Polling=500;p.LOD=1;return p;});Ok("K-snake X11: written",!c.Bad&&c.Base.DPI==2400&&c.Base.Polling==500&&c.Base.LOD==1&&x.Log.Contains("55-0F-AE-0A-2F-01-01-00-00-02-03-06-03-20-03-B0-04-60-09-80-0C-88-13-E0"));
  Ok("K-snake X11: the rest untouched",Enumerable.Range(0,65).All(i=>x.Reply[i]==old[i]||new[]{11,18,19,50}.Contains(i))&&x.Reply[56]==0x12);
  foreach(int v in new[]{200,12000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("K-snake X11: DPI "+v,!c.Bad&&c.Base.DPI==v&&(x.Reply[18]|x.Reply[19]<<8)==v);}
  x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("K-snake X11: ignored change reported",c.Bad&&c.Base.DPI==12000);
  x=new SimKsnake{On=false};c=MakerTests.Make(x);Ok("K-snake X11: asleep",c.Ms==null&&c.Items[0].Asleep);x.On=true;c.Poll().Wait();Ok("K-snake X11: wakes up",c.Ms!=null);
  c=MakerTests.Make(new SimKsnake{Usb="M2-NEX"});Ok("Noir M2-NEX: named, asks first",c.Info.Name=="Noir M2-NEX"&&!c.Info.Safe);c=MakerTests.Make(new SimKsnake{Usb="AJAZZ AJ139 V2 MC",Vid=0xA8A4});Ok("AJ139 V2 MC: named, asks first",c.Info.Name=="AJAZZ AJ139 V2 MC"&&!c.Info.Safe);
  foreach(byte b in new byte[]{0,0xFF}){x=new SimKsnake();for(int i=10;i<65;i++)x.Reply[i]=b;c=MakerTests.Make(x);Ok("K-snake: empty settings not shown "+b,c.Ms==null&&c.Items[0].Url!=null);}
  x=new SimKsnake();c=MakerTests.Make(x);Ok("K-snake X11: battery, late settings reply skipped",Cell(c,67,true)&&x.Log.Contains("55-30-A5-0B-2E-01-01-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00"));Ok("K-snake X11: battery, not charging, unknown state",Cell(MakerTests.Make(new SimKsnake{Plug=0}),67,false)&&Cell(MakerTests.Make(new SimKsnake{Plug=8}),67,null));
  c=MakerTests.Make(new SimKsnake{Cell=200});Ok("K-snake X11: battery nonsense not shown",c.MsPower==null&&c.Base.DPI==1600);c=MakerTests.Make(new SimKsnake{Notices=1});Ok("K-snake X11: a notice is not taken for the battery",c.MsPower==null&&c.Base.DPI==1600);
  foreach(string usb in new[]{"K-snake X11","M2-NEX","AJ139 V2 MC"}){x=new SimKsnake{Usb=usb};c=MakerTests.Make(x);Ok(usb+": sleep read",c.Info.Extras.Select(e=>e.Key).SequenceEqual(new[]{"sleep"})&&c.Base.Ask("sleep",9)==600);old=(byte[])x.Reply.Clone();x.Log.Clear();MakerTests.Put(c,p=>{p.DPI=2400;p.LOD=1;return p.With("sleep",3600);});Ok(usb+": sleep written with DPI and height, the rest untouched",!c.Bad&&c.Base.DPI==2400&&c.Base.LOD==1&&x.Reply[53]==60&&Enumerable.Range(0,65).All(i=>x.Reply[i]==old[i]||new[]{18,19,50,53}.Contains(i)));}
  x.Log.Clear();MakerTests.Put(c,p=>p.With("sleep",60));Ok("K-snake: one write for one setting",!c.Bad&&x.Reply[53]==1&&x.Log.Count(l=>l.StartsWith("55-0F"))==1);x.Deaf=true;MakerTests.Put(c,p=>p.With("sleep",180));Ok("K-snake: ignored sleep time reported",c.Bad&&c.Base.Ask("sleep",9)==60);x=new SimKsnake();x.Reply[53]=0;c=MakerTests.Make(x);Ok("K-snake: odd sleep time not offered",c.Ms!=null&&c.Info.Extras.Length==0);
 }
}
