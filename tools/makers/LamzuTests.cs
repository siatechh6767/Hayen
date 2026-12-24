using System;using System.Linq;using Hayen;
static class LamzuTests{
 public static readonly Device[] Devices={new SimLamzu().Device,new SimLamzu{Vendor=0x373E,Pid=0x46}.Device};
 static bool Cell(Core c,int percent,bool? on){return c.MsPower!=null&&c.MsPower.Percent==percent&&c.MsPower.Charging==on;}
 public static void Run(Action<string,bool> Ok){
  var s=new SimLamzu();var c=MakerTests.Make(s);Ok("LAMZU Inca: read",c.Info.Name=="LAMZU Inca 8K"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==1&&c.Base.Motion&&!c.Base.Hyper&&c.Info.Toggles.Length==3&&c.Info.Max==30000&&!c.MsTrusted);
  Ok("LAMZU: request bytes, reading only",s.Log[0]=="00-00-02-01-00-85-00-00-00-00-00-00-00-00"&&s.Log[1]=="00-00-02-0A-01-81-01-06-00-00-00-00-00-00"&&s.Log.All(l=>Convert.ToInt32(l.Substring(15,2),16)>=0x80));
  var old=(byte[])s.Table.Clone();s.Log.Clear();MakerTests.Put(c,p=>{p.DPI=1650;p.Polling=8000;p.LOD=0;p.Motion=false;p.Hyper=true;p.Snap=true;return p;});
  Ok("LAMZU: written",!c.Bad&&c.Base.DPI==1650&&s.Rate==0x80&&s.Lod==0x87&&!s.Flags[0]&&s.Flags[1]&&s.Flags[2]);Ok("LAMZU: DPI bytes, other stages kept",s.Log.Contains("00-00-02-0E-01-01-01-03-01-90-01-90-06-72")&&s.Table.Where((b,i)=>i<6||i>9).SequenceEqual(old.Where((b,i)=>i<6||i>9)));
  Ok("LAMZU: only known changes sent",s.Log.Where(l=>Convert.ToInt32(l.Substring(15,2),16)<0x80).All(l=>l.Substring(12,2)=="01")&&s.Log.Count(l=>Convert.ToInt32(l.Substring(15,2),16)<0x80)==6);
  foreach(int v in new[]{50,30000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("LAMZU: "+v+" DPI",!c.Bad&&c.Base.DPI==v);}s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("LAMZU: ignored change reported",c.Bad&&c.Base.DPI==30000);
  s=new SimLamzu{Pid=0x10,On=false};c=MakerTests.Make(s);Ok("LAMZU: asleep",c.Ms==null&&c.Items[0].Asleep);s.On=true;c.Poll().Wait();Ok("LAMZU: wakes up",c.Ms!=null&&c.Base.DPI==800);
  s=new SimLamzu{Stage=5};c=MakerTests.Make(s);Ok("LAMZU: a stage that is not there is not shown",c.Ms==null&&c.Items[0].Url!=null);s=new SimLamzu();s.Table[6]=0xFF;Ok("LAMZU: impossible DPI is not shown",MakerTests.Make(s).Ms==null);
  s=new SimLamzu{Pid=1,Paired=0x5A};c=MakerTests.Make(s);Ok("LAMZU shared receiver: the mouse behind it",c.Info.Name=="LAMZU Inca V2 (LM20)"&&c.Info.Max==50000&&c.Info.Rates.Last()==8000);s.Paired=0x7777;Ok("LAMZU shared receiver: unknown mouse left alone",MakerTests.Make(s).Ms==null);
  s=new SimLamzu{NoSnap=true};s.Table[8]=1;c=MakerTests.Make(s);Ok("LAMZU: missing switch, unused Y ignored",c.Info.Toggles.Length==2&&c.Base.DPI==800);s.Flags[3]=true;c=MakerTests.Make(s);MakerTests.Put(c,p=>{p.DPI=1600;return p;});Ok("LAMZU: different X and Y left alone",c.Bad&&s.Table[8]==1);
  s=new SimLamzu{Vendor=0x373E,Pid=0x32,Target=0,Lod=0x15};s.Table[25]=0x99;s.Table[0]=2;c=MakerTests.Make(s);Ok("LunaFury: read from profile 2, odd height not offered",c.Info.Name=="LunaFury LUNA33"&&c.Base.DPI==800&&c.Info.Lods==null);s.Log.Clear();MakerTests.Put(c,p=>{p.DPI=1200;return p;});Ok("LunaFury: whole table goes back",!c.Bad&&s.Table[25]==0x99&&s.Table[0]==2&&s.Log.Any(l=>l.StartsWith("00-00-00-1A-01-01-02-03-01-90-01-90-04-B0")));
  s=new SimLamzu{Vendor=0x373E,Pid=9,Lod=2};c=MakerTests.Make(s);Ok("Akitsu 3395: two heights, 26000",c.Info.Lods.Length==2&&c.Base.LOD==1&&c.Info.Max==26000);MakerTests.Put(c,p=>{p.LOD=0;return p;});Ok("Akitsu 3395: height",!c.Bad&&s.Lod==1);
  Ok("LAMZU: "+LamzuModels.Models.Count+" numbers, all different",LamzuModels.Models.Count==74&&LamzuModels.Models.Select(m=>m.Vendor<<16|m.Product).Distinct().Count()==LamzuModels.Models.Count);
  Ok("LAMZU: other interfaces and products not touched",Maker.Of(new Device{Vendor=0x37B0,Product=0x10,Page=0xFFFF,Usage=1})==null&&Maker.Of(new Device{Vendor=0x37B0,Product=2,Page=0xFFFF,Feature=65})==null);
  s=new SimLamzu();c=MakerTests.Make(s);Ok("LAMZU: battery, charging",Cell(c,64,true)&&s.Log.Contains("00-00-02-02-00-83-00-00-00-00-00-00-00-00"));Ok("LAMZU: battery, not charging, unknown state",Cell(MakerTests.Make(new SimLamzu{Plug=0}),64,false)&&Cell(MakerTests.Make(new SimLamzu{Plug=7}),64,null));c=MakerTests.Make(new SimLamzu{Cell=130});Ok("LAMZU: battery nonsense not shown",c.MsPower==null&&c.Base.DPI==800);
  s=new SimLamzu{Vendor=0x373E,Pid=0x32,Target=0};c=MakerTests.Make(s);Ok("LunaFury: battery on the cable, other address",Cell(c,64,true)&&s.Log.Contains("00-00-00-02-00-83-00-00-00-00-00-00-00-00"));
 }
}
