using System;using System.Linq;using Hayen;
static class FinalmouseTests{
 public static readonly Device[] Devices={new SimFinalmouse().Device,new SimStarlight().Device,new SimStarlight{Pid=0x0301}.Device,new SimStarlight{Pid=0x0310}.Device,new SimStarlight{Pid=0x0311}.Device};
 public static void Run(Action<string,bool> Ok){int pace=MouseSession.Pace;MouseSession.Pace=0;try{
  var s=new SimFinalmouse();var c=MakerTests.Make(s);Ok("Finalmouse UltralightX: read",c.Info.Name=="Finalmouse UltralightX"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==0&&c.Info.Toggles.Length==0&&!c.MsTrusted);
  Ok("Finalmouse UltralightX: request bytes, questions only",s.Log.Distinct().SequenceEqual(new[]{"04-02-95-00-00-00-00-00","04-02-E0-00-00-00-00-00"}));
  s.Log.Clear();MakerTests.Put(c,p=>{p.DPI=1600;return p;});Ok("Finalmouse UltralightX: DPI written, nothing else sent",!c.Bad&&s.Dpi==1600&&s.Rate==1000&&s.Lod==1&&s.Log.Where(l=>l[4]!='2').SequenceEqual(new[]{"04-04-90-02-40-06-00-00"}));
  MakerTests.Put(c,p=>{p.Polling=8000;p.LOD=1;return p;});Ok("Finalmouse UltralightX: polling and lift-off written",!c.Bad&&s.Dpi==1600&&s.Rate==8000&&s.Lod==2&&s.Log.Contains("04-04-91-02-40-1F-00-00")&&s.Log.Contains("04-03-95-01-02-00-00-00"));
  foreach(int v in new[]{50,26000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Finalmouse UltralightX: "+v+" DPI",!c.Bad&&s.Dpi==v);}
  s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Finalmouse UltralightX: ignored change reported",c.Bad&&c.Base.DPI==26000);
  s=new SimFinalmouse{On=false};c=MakerTests.Make(s);Ok("Finalmouse UltralightX: asleep",c.Ms==null&&c.Items[0].Asleep);s.On=true;c.Poll().Wait();Ok("Finalmouse UltralightX: wakes",c.Base.DPI==800);
  s=new SimFinalmouse{NoHeight=true};c=MakerTests.Make(s);Ok("Finalmouse UltralightX: lift-off not offered when not reported",c.Ms!=null&&c.Info.Lods==null);s.Dpi=0;c=MakerTests.Make(s);Ok("Finalmouse UltralightX: a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url!=null);
  // 3.856 V lies 116/140 of the way from 3.74 (25 %) to 3.88 (50 %): 45.7
  s=new SimFinalmouse();c=MakerTests.Make(s);Ok("Finalmouse battery: by voltage, nothing more asked",c.MsPower!=null&&c.MsPower.Percent==46&&c.MsPower.Charging==null&&s.Log.Distinct().Count()==2);
  foreach(var t in new[]{new{V=4170,P=75},new{V=4380,P=100},new{V=3660,P=10}}){s.Volt=t.V;c=MakerTests.Make(s);Ok("Finalmouse battery: "+t.V+" mV",c.MsPower!=null&&c.MsPower.Percent==t.P);}
  s.Soc=82;s.Plug=1;c=MakerTests.Make(s);Ok("Finalmouse battery: own percentage first, charging",c.MsPower!=null&&c.MsPower.Percent==82&&c.MsPower.Charging==true);s.Plug=0;c=MakerTests.Make(s);Ok("Finalmouse battery: not charging",c.MsPower!=null&&c.MsPower.Charging==false);
  s.Soc=101;c=MakerTests.Make(s);Ok("Finalmouse battery: nonsense percentage not shown, DPI is",c.MsPower==null&&c.Base.DPI==800);s.Soc=-1;foreach(int v in new[]{0,2900,9000}){s.Volt=v;c=MakerTests.Make(s);Ok("Finalmouse battery: "+v+" mV not shown, DPI is",c.MsPower==null&&c.Base.DPI==800);}
  s=new SimFinalmouse();c=MakerTests.Make(s);Ok("Finalmouse UltralightX: no extra settings",c.Ms!=null&&c.Info.Extras.Length==0&&c.Base.More==null);Slx(Ok);
 }finally{MouseSession.Pace=pace;}}
 static void Slx(Action<string,bool> Ok){
  Func<Core,string> keys=k=>string.Join(",",k.Info.Extras.Select(e=>e.Key));string n="Finalmouse Starlight X: ";
  var s=new SimStarlight();var c=MakerTests.Make(s);Ok(n+"read",c.Info.Name=="Finalmouse Starlight X"&&c.Base.DPI==800&&c.Base.Polling==8000&&c.Info.Rates.SequenceEqual(new[]{8000})&&c.Base.LOD==1&&c.Info.Lods.Length==4&&!c.MsTrusted&&c.MsPower.Percent==82&&c.MsPower.Charging==false);
  Ok(n+"click settings read, left and right told apart",keys(c)=="clickL,clickR,actmmL,actmmR,rtumL,rtumR"&&c.Base.Ask("clickL",9)==0&&c.Base.Ask("clickR",9)==1&&c.Base.Ask("actmmL",0)==9&&c.Base.Ask("actmmR",0)==12&&c.Base.Ask("rtumL",0)==200&&c.Base.Ask("rtumR",0)==220);
  string rest="-00-00-00-00-00-00-00-00-00-00-00-00";Ok(n+"four questions only",s.Log.Distinct().SequenceEqual(new[]{"01-02-9F-00"+rest,"01-02-B5-00"+rest,"01-02-99-00"+rest,"01-02-E0-00"+rest}));Func<string[]> sent=()=>s.Log.Where(l=>l[4]!='2').ToArray();
  s.Log.Clear();MakerTests.Put(c,p=>p.With("actmmL",40));Ok(n+"depth, exact bytes, rest of the block as it was",!c.Bad&&sent().SequenceEqual(new[]{"01-0E-B5-0C-0C-00-28-00-DC-00-C8-00-2C-01-5E-01"})&&s.Click.SequenceEqual(new byte[]{1,0,2,1,0,1}));
  s.Log.Clear();MakerTests.Put(c,p=>p.With("clickL",1));Ok(n+"click mode, exact bytes, rest of the block as it was",!c.Bad&&sent().SequenceEqual(new[]{"01-08-9F-06-01-01-02-01-00-01-00-00-00-00-00-00"}));
  s.Log.Clear();MakerTests.Put(c,p=>{p.DPI=1600;p.LOD=3;return p.With("actmmL",1).With("actmmR",2).With("rtumL",150).With("rtumR",250).With("clickL",0).With("clickR",0);});Ok(n+"everything in one go",!c.Bad&&s.Dpi==1600&&s.Lod==3&&s.Rate==8000&&s.Tmr.SequenceEqual(new byte[]{2,0,1,0,250,0,150,0,44,1,94,1})&&s.Click.SequenceEqual(new byte[]{0,0,2,1,0,1})&&sent().Contains("01-04-90-02-40-06-00-00-00-00-00-00-00-00-00-00")&&sent().Contains("01-03-99-01-03-00-00-00-00-00-00-00-00-00-00-00"));
  Ok(n+"never calibration, pairing, profiles or restart",s.Log.All(l=>new[]{"9F","B5","99","E0","90"}.Contains(l.Substring(6,2))));
  foreach(int i in new[]{0,1,2,3}){MakerTests.Put(c,p=>{p.LOD=i;return p;});Ok(n+"lift-off "+c.Info.Lods[i],!c.Bad&&s.Lod==new[]{7,2,15,3}[i]);}foreach(int v in new[]{50,26000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok(n+v+" DPI",!c.Bad&&s.Dpi==v);}
  s.Deaf=true;MakerTests.Put(c,p=>p.With("actmmR",30));Ok(n+"ignored change reported",c.Bad&&c.Base.Ask("actmmR",0)==2);
  s=new SimStarlight{Click=new byte[]{0,1},Tmr=new byte[]{12,0,9,0,220,0,200,0}};c=MakerTests.Make(s);MakerTests.Put(c,p=>p.With("clickR",1).With("rtumR",150));Ok(n+"short blocks stay short",!c.Bad&&s.Click.SequenceEqual(new byte[]{1,1})&&s.Tmr.SequenceEqual(new byte[]{12,0,9,0,150,0,200,0}));
  Ok(n+"uncalibrated depth is not offered",keys(MakerTests.Make(new SimStarlight{Tmr=new byte[]{0,0,9,0,220,0,200,0}}))=="clickL,clickR");Ok(n+"odd rapid trigger is not offered",keys(MakerTests.Make(new SimStarlight{Tmr=new byte[]{12,0,9,0,0,0,200,0}}))=="clickL,clickR");Ok(n+"odd click mode is not offered",keys(MakerTests.Make(new SimStarlight{Click=new byte[]{0,7}}))=="actmmL,actmmR,rtumL,rtumR");
  c=MakerTests.Make(new SimStarlight{Lod=8});Ok(n+"another height is left alone",c.Ms!=null&&c.Info.Lods==null);c=MakerTests.Make(new SimStarlight{Rate=77});Ok(n+"odd polling rate not shown",c.Ms!=null&&c.Info.Rates.Length==0);c=MakerTests.Make(new SimStarlight{Soc=101});Ok(n+"nonsense battery not shown",c.Ms!=null&&c.MsPower==null);
  s=new SimStarlight{On=false};c=MakerTests.Make(s);Ok(n+"asleep",c.Ms==null&&c.Items[0].Asleep);s.On=true;s.Link=0;c.Poll().Wait();Ok(n+"receiver without its mouse",c.Ms==null);s.Link=1;c.Poll().Wait();Ok(n+"wakes",c.Ms!=null&&c.Base.DPI==800);
  Ok(n+"replies under another report number do not count",MakerTests.Make(new SimStarlight{Speaks=5}).Ms==null);c=MakerTests.Make(new SimStarlight{Dpi=0});Ok(n+"a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url!=null);c=MakerTests.Make(new SimStarlight{Pid=0x0310});Ok(n+"on the cable",c.Ms!=null&&c.Base.DPI==800);
 }
}
