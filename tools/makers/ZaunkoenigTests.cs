using System;using System.Linq;using Hayen;
static class ZaunkoenigTests{
 public static readonly Device[] Devices={new SimZaunkoenig().Device,new SimZaunkoenig{Pid=0xA3CF}.Device};
 public static void Run(Action<string,bool> Ok){
  // E00F: main button swapped, snap on, high speed, 8000 Hz, 1 mm, step 15 = 800 DPI
  var s=new SimZaunkoenig{Word=0xE00F};var c=MakerTests.Make(s);Ok("M3K: read, nothing written",c.Info.Name=="Zaunkoenig M3K"&&c.Base.DPI==800&&c.Base.Polling==8000&&c.Base.LOD==0&&c.Info.Lods.Length==3&&c.Info.Max==20000&&c.Info.Toggles.Length==0&&!c.MsTrusted&&s.Log.Count==0);
  // 1600 = step 31 (1F), 3 mm = 2 << 9 (400), 2000 Hz = 2 << 11 (1000)
  MakerTests.Put(c,p=>{p.DPI=1600;p.Polling=2000;p.LOD=2;return p;});Ok("M3K: one message, button and snap kept",!c.Bad&&s.Word==0xF41F&&s.Log.SequenceEqual(new[]{"03-1F-F4-00-00"})&&!s.Reset);
  foreach(int v in new[]{50,20000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("M3K: "+v+" DPI",!c.Bad&&c.Base.DPI==v&&(s.Word&0x1FF)==v/50-1);}
  s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("M3K: ignored change reported",c.Bad&&c.Base.DPI==20000);
  s=new SimZaunkoenig{Word=0x080F};c=MakerTests.Make(s);Ok("M3K at full speed: 1000 Hz only",c.Base.Polling==1000&&c.Info.Rates.SequenceEqual(new[]{1000}));MakerTests.Put(c,p=>{p.DPI=850;return p;});Ok("M3K at full speed: stored rate kept",!c.Bad&&s.Word==0x0810);
  s=new SimZaunkoenig{Pid=0xA3CF,Word=0x2407};c=MakerTests.Make(s);Ok("M2K: read",c.Info.Name=="Zaunkoenig M2K"&&c.Base.DPI==800&&c.Base.LOD==0&&c.Info.Lods.SequenceEqual(new[]{"2 mm","3 mm"})&&c.Info.Max==12000);MakerTests.Put(c,p=>{p.DPI=12000;p.LOD=1;p.Polling=1000;return p;});Ok("M2K: written",!c.Bad&&s.Word==0x3E77);
  Ok("M2K: unknown height not shown",MakerTests.Make(new SimZaunkoenig{Pid=0xA3CF,Word=0x2007}).Ms==null);Ok("M3K: DPI beyond the sensor not shown",MakerTests.Make(new SimZaunkoenig{Word=0x21FF}).Ms==null);Ok("M3K: other firmware left alone",MakerTests.Make(new SimZaunkoenig{Word=0x200F,Firmware="v0.7"}).Ms==null);Ok("M3K: no answer",MakerTests.Make(new SimZaunkoenig{On=false}).Ms==null);
  // snap is bit 14 (4000)
  foreach(int pid in new[]{0xA462,0xA3CF}){s=new SimZaunkoenig{Pid=pid,Word=0xE40F};c=MakerTests.Make(s);string n="Zaunkoenig "+pid.ToString("x4")+": ";Ok(n+"snap read",c.Info.Extras.Select(e=>e.Key).SequenceEqual(new[]{"snap"})&&c.Base.Ask("snap",9)==1);int dpi=pid==0xA462?1600:3200;MakerTests.Put(c,p=>{p.DPI=dpi;return p.With("snap",0);});Ok(n+"snap off together with DPI, button and speed kept",!c.Bad&&s.Word==0xA41F&&s.Log.SequenceEqual(new[]{"03-1F-E4-00-00","03-1F-A4-00-00"})&&!s.Reset);
   s.Log.Clear();MakerTests.Put(c,p=>p.With("snap",1));Ok(n+"snap on, one message",!c.Bad&&s.Word==0xE41F&&s.Log.SequenceEqual(new[]{"03-1F-E4-00-00"}));s.Deaf=true;MakerTests.Put(c,p=>p.With("snap",0));Ok(n+"ignored snap reported",c.Bad&&c.Base.Ask("snap",9)==1);}
 }
}
