// Wallhack K-001, AULA WIN 60 and 68 HE MAX, Epomaker G84 HE, against simulated keyboards built from the published frames.
using System;using System.Collections.Generic;using System.Linq;using System.Threading.Tasks;using Hayen;
static class SparkLinkHallTests{
 public static readonly Device[] Devices={new SimSparkLinkKeys().Device,new SimSparkLinkKeys(0x0999).Device,new Device{Vendor=0x1CAA,Product=0x0806,Page=0xFFA0,Usage=1,Input=65,Output=65},new SimSparkLinkKeys(0x1901).Device,new SimSparkLinkKeys(0x1902).Device,new SimSparkLinkEpoKeys().Device};
 static bool Has(List<string> log,string hex){return log.Any(x=>x.StartsWith(hex.ToUpperInvariant())&&x.Substring(hex.Length).All(c=>c=='0'));} // the whole frame, zeros after it
 static bool Same(Dictionary<int,int> a,Dictionary<int,int> b,params int[] but){return a.All(x=>but.Contains(x.Key>>8)||b[x.Key]==x.Value);}
 static bool Throws(Action a,string text){try{a();}catch(Exception e){return e.Message==text;}return false;}
 static void Drop(Core k){k.DropPair(k.MagDraft.Pairs[0]);k.ApplySwitches().Wait();}
 public static void Run(Action<string,bool> Ok){Wallhack(Ok);Aula(Ok,0x1901);Aula(Ok,0x1902);Epo(Ok);Map(Ok,0x0806);Map(Ok,0x1901);NoMap(Ok);EpoMap(Ok);}

 static void Wallhack(Action<string,bool> Ok){
  const string N="K-001: ";const int Q=20,W=26,E=8,S=22,A=4,D=7;var f=new SimSparkLinkKeys();var c=HallTests.Make(f);
  Ok(N+"found, 68 keys, its own keys named",c.Kb!=null&&c.Def.Name=="Wallhack K-001"&&c.Def.Keys.Count==68&&!c.Def.Safe&&!c.Trusted&&!c.Board.View&&c.Def.Keys.Any(k=>k.Label=="AP")&&c.Def.Keys.Any(k=>k.Label=="Play")&&c.Def.Keys.Count(k=>k.Label=="Fn")==1);c.Trust().Wait();
  Ok(N+"connecting only reads",f.Writes==0&&f.Bad.Count==0&&f.Log.Count>400&&f.Log.All(x=>x.StartsWith("5C06")&&x.Substring(4,2)=="01"||x.Substring(4,2)=="2B"||x.Substring(4,2)=="23"&&x.Substring(8,2)=="00"));
  Ok(N+"published greeting and matrix frames",Has(f.Log,"5c06019701020304ffff")&&Has(f.Log,"5c032bc0000001")&&Has(f.Log,"5c032bc2000203")&&Has(f.Log,"5c032bc4000405"));
  Ok(N+"no rate, no light, no dead zones",c.Board.Rates.Length==0&&c.Board.Zones.Count==0&&!c.Mag.HasTop&&!c.Mag.HasBottom&&c.Mag.Modes.SequenceEqual(new[]{Magnet.Last,Magnet.First,Magnet.Second})&&HallTests.At(c,"W").Act==1200&&!HallTests.At(c,"W").Rapid);
  var was=new Dictionary<int,int>(f.F);f.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Act=500;t.Rapid=true;t.Down=400;t.Up=600;return t;});
  Ok(N+"four values in one frame, groups after it, one per frame",f.Log.Any(x=>x.StartsWith("5C1123")&&x.Substring(8,34)=="011A0830001A04F4011A1490011A155802"));
  Ok(N+"groups",f.Log.Any(x=>x.StartsWith("5C0523")&&x.Substring(8,10)=="011AFF0100")&&f.Log.Any(x=>x.StartsWith("5C0523")&&x.Substring(8,10)=="011AFE0100")&&f.Writes==3&&f.F[W<<8|0xFF]==1&&f.F[W<<8|0xFE]==1);
  Ok(N+"other keys and unknown fields untouched, confirmed, no save order",Same(was,f.F,W)&&f.F[W<<8|0x16]==0x77&&f.F[W<<8]==W&&!c.Bad&&!c.MagDirty&&f.Saves==0&&f.Bad.Count==0);
  HallTests.Put(c,new[]{"E","Q"},t=>{t.Act=800;return t;});Ok(N+"another value makes the next group, rapid trigger groups untouched",f.F[E<<8|0xFF]==2&&f.F[Q<<8|0xFF]==2&&f.F[E<<8|0xFE]==0&&f.F[E<<8|8]==0x10&&!c.Bad);
  f.Log.Clear();HallTests.Put(c,new[]{"E","Q"},t=>{t.Act=900;return t;});Ok(N+"a whole group keeps its number",f.F[E<<8|0xFF]==2&&f.F[Q<<8|0xFF]==2&&f.Log.All(x=>!(x.StartsWith("5C0523")&&x.Substring(8,2)=="01"))&&!c.Bad);
  HallTests.Put(c,new[]{"E"},t=>{t.Act=1200;return t;});Ok(N+"back at the common value: in no group",f.F[E<<8|0xFF]==0&&!c.Bad);
  HallTests.Put(c,new[]{"E"},t=>{t.Act=700;return t;});Ok(N+"part of a group leaves for a new one",f.F[E<<8|0xFF]==3&&f.F[Q<<8|0xFF]==2&&!c.Bad);
  HallTests.Put(c,new[]{"W"},t=>{t.Rapid=false;return t;});Ok(N+"rapid trigger off leaves its group, actuation group stays",f.F[W<<8|8]==0x10&&f.F[W<<8|0xFE]==0&&f.F[W<<8|0xFF]==1&&!c.Bad);
  f.F[D<<8|8]=0x140;c.Scan().Wait();HallTests.Put(c,new[]{"D"},t=>{t.Down=500;return t;});Ok(N+"continuous rapid trigger and the upper byte are kept",f.F[D<<8|8]==0x140&&f.F[D<<8|0x14]==500&&!c.Bad);
  f.F[A<<8|8]=0;c.Scan().Wait();HallTests.Put(c,new[]{"A"},t=>{t.Act=600;return t;});Ok(N+"a key on the common mode gets its own",f.F[A<<8|8]==0x10&&f.F[A<<8|4]==600&&!c.Bad);
  int w=f.Writes;c.ApplySwitches().Wait();Ok(N+"no change, nothing written",f.Writes==w);c.MarkAll(new[]{HallTests.Key(c,"S")});c.EditTune(t=>{t.Act=900;return t;});c.Ask=(h,t,o)=>Task.FromResult(false);c.ApplySwitches().Wait();Ok(N+"cancel writes nothing",f.Writes==w&&c.MagDirty);c.ResetSwitches();c.Ask=(h,t,o)=>Task.FromResult(true);
  // SOCD
  f.Log.Clear();HallTests.Pair(c,"W","S",0);Ok(N+"captured pair frame of W and S byte for byte",f.Log.Any(x=>x.StartsWith("5C0A2C")&&x.Substring(8,20)=="011A1600161A00000000")&&(f.F[W<<8|8]&15)==8&&(f.F[S<<8|8]&15)==8&&!c.Bad&&!c.MagDirty&&c.MagBase.Pairs.Count==1);
  HallTests.Pair(c,"S","W",1);Ok(N+"first key wins, although the keyboard turns the pair round",!c.Bad&&c.MagBase.Pairs.Count==1&&c.MagBase.Pairs[0].Mode==1&&c.MagBase.Pairs[0].A==S&&f.Rows[W][8]==1&&f.Rows[W][1]==S);
  var other=HallTests.Make(f);Ok(N+"a new connection sees the same winner",other.MagBase.Pairs.Count==1&&(other.MagBase.Pairs[0].A==S?other.MagBase.Pairs[0].Mode==1:other.MagBase.Pairs[0].Mode==2));
  f.Log.Clear();HallTests.Put(c,new[]{"S"},t=>{t.Act=1000;return t;});Ok(N+"a tuned key stays paired",(f.F[S<<8|8]&15)==8&&c.MagBase.Pairs.Count==1&&!c.Bad);
  f.Log.Clear();Drop(c);Ok(N+"removing clears both keys and sends no pair frame",f.F[W<<8|8]==0x10&&f.F[S<<8|8]==0x10&&!f.Log.Any(x=>x.Substring(4,2)=="2C"&&x.Substring(8,2)=="01")&&!c.Bad&&c.MagBase.Pairs.Count==0);
  f.F[E<<8|8]=0x11;c.Scan().Wait();w=f.Writes;HallTests.Pair(c,"Q","E",0);Ok(N+"a key with another job is refused before anything is sent",c.Bad&&f.Writes==w&&f.F[E<<8|8]==0x11);c.ResetSwitches();f.F[E<<8|8]=0x10;c.Scan().Wait();
  // trouble
  HallTests.Pair(c,"A","D",2);for(int step=1;step<=4;step++)foreach(bool mute in new[]{false,true}){
   was=new Dictionary<int,int>(f.F);var row=(byte[])f.Rows[A].Clone();if(mute)f.Mute=f.Writes+step;else f.FailAt=f.Writes+step;c.DropPair(c.MagDraft.Pairs[0]);HallTests.Put(c,new[]{"A","Q"},t=>{t.Act=1500;t.Rapid=!t.Rapid;return t;});
   Ok(N+"write "+step+(mute?" unanswered":" refused")+": everything put back and reported",c.Bad&&Same(was,f.F)&&f.Rows[A].Skip(1).SequenceEqual(row.Skip(1))&&c.MagBase.Pairs.Count==1&&f.Bad.Count==0);f.Mute=f.FailAt=-1;c.ResetSwitches();}
  was=new Dictionary<int,int>(f.F);f.Deaf=Q;HallTests.Put(c,new[]{"Q","S"},t=>{t.Act=2000;return t;});Ok(N+"a key that does not take it: the other is put back",c.Bad&&Same(was,f.F));f.Deaf=-1;
  Ok(N+"nothing outside the known commands was ever sent",f.Bad.Count==0&&f.Log.All(x=>new[]{"01","2B","23","2C"}.Contains(x.Substring(4,2))));
  using(var k=new SparkLinkKeys.Link(new SimBus{Keyboard=false,Mouse=false,Fake=f},f.Device)){w=f.Log.Count;Func<int,byte[],bool> no=(cmd,q)=>Throws(()=>k.Ask(cmd,r=>true,q),"Command not allowed");
   Ok(N+"reset, save, loader, calibration, the Fn key, unknown assignments cannot be sent",no(0,new byte[]{0x11,0xFF,0xFF})&&no(0,new byte[]{2,0xFF,0xFF})&&no(0,new byte[]{0x50,0,0xFF,0xFF})&&no(0x23,new byte[]{1,1,0,4,0})&&no(0x23,new byte[]{1,1,1,4,0})&&no(0x23,new byte[]{1,W,0,0xFA,0})&&no(0x23,new byte[]{1,W,0,1,0xF0})&&no(0x23,new byte[]{1,W,2,4,0})&&no(0x23,new byte[]{1,W,0x16,4,0})&&no(0x2B,new byte[]{1,0,1})&&no(0x2D,new byte[]{1,4,7,7,4})&&no(0x18,new byte[45])&&no(0x0F,new byte[]{1})&&f.Log.Count==w);}
  // other firmware and products
  var g=new SimSparkLinkKeys{Firmware="App_V1.2.001000"};c=HallTests.Make(g);Ok(N+"other firmware asks first",c.Kb!=null&&!c.Def.Safe&&!c.Trusted);c.MarkAll(new[]{HallTests.Key(c,"W")});c.EditTune(t=>{t.Act=500;return t;});c.ApplySwitches().Wait();Ok(N+"nothing sent before that",g.Writes==0);c.Trust().Wait();c.ApplySwitches().Wait();Ok(N+"then works",g.F[W<<8|4]==500&&!c.Bad);
  c=HallTests.Make(new SimSparkLinkKeys(0x0999));Ok(N+"another Wallhack product, unverified",c.Kb!=null&&c.Def.Name=="Wallhack"&&!c.Def.Safe);
  foreach(var x in new[]{new SimSparkLinkKeys{RunMode=0xFF},new SimSparkLinkKeys{Firmware="Boot_V1.0"}}){c=HallTests.Make(x);Ok(N+"firmware loader gets one question and no more",c.Kb==null&&x.Log.Count<=4&&x.Log.All(y=>y.Substring(4,2)=="01")&&c.Items[0].Url=="https://terminal.wallhack.com/");}
 }

 static void Aula(Action<string,bool> Ok,int product){
  string N="AULA "+product.ToString("X")+": ";const int S=22,W=26;var f=new SimSparkLinkKeys(product);var c=HallTests.Make(f);bool safe=product==0x1902;
  Ok(N+"found, 68 keys",c.Kb!=null&&c.Def.Name==(safe?"AULA WIN 60 HE MAX":"AULA WIN 68 HE MAX")&&c.Def.Keys.Count==68&&c.Def.Safe==safe&&c.Trusted==safe&&!c.Board.View);
  Ok(N+"connecting only reads",f.Writes==0&&f.Bad.Count==0);Ok(N+"published questions byte for byte",new[]{"5c06019701020304ffff","5c03009326ffff","5c03009301ffff","5c03009325ffff","5c0400945007ffff","5c032bc0000001","5c2c18d50000000000000000ff000000ff000000ff000000ff000000ff000000ff000000ff"}.All(x=>Has(f.Log,x)));
  Ok(N+"limits, values, light and rate",c.Mag.Step==10&&c.Mag.MinAct==100&&c.Mag.MaxAct==3400&&c.Mag.MaxDead==1000&&HallTests.At(c,"S").Act==1100&&HallTests.At(c,"S").Down==550&&HallTests.At(c,"S").Rapid&&HallTests.At(c,"S").Bottom==0&&c.Board.Rate==1000&&c.Board.Rates.Length==7&&c.Board.Zones.Count==1&&c.Board.Lights[0].Effect==1&&c.Board.Lights[0].Bright==4&&c.Board.Lights[0].Hue==0&&c.Board.Lights[0].Sat==255);
  if(!safe){c.MarkAll(new[]{HallTests.Key(c,"S")});c.EditTune(t=>{t.Act=500;return t;});c.ApplySwitches().Wait();Ok(N+"asks before the first change",f.Writes==0);c.ResetSwitches();}
  var was=new Dictionary<int,int>(f.F);f.Log.Clear();HallTests.Put(c,new[]{"S"},t=>{t.Down=t.Up=550;t.Act=500;t.Down=380;return t;});
  Ok(N+"only the changed fields, padded frame, saved",f.Log.Any(x=>x.StartsWith("5C392324011604F40116147C01"+new string('0',20)))||f.Log.Any(x=>x.StartsWith("5C3923")&&x.Substring(8).StartsWith("011604F40116147C01"+new string('0',80))));
  Ok(N+"others untouched, unset dead zone kept, saved",Same(was,f.F,S)&&f.F[S<<8|0x17]==0xFFFF&&f.Saves==1&&Has(f.Log,"5c03009302ffff")&&Same(f.F,f.Flash)&&!c.Bad&&!c.MagDirty);
  f.F[W<<8|8]=0x100;c.Scan().Wait();Ok(N+"a key without own values shows the common one",HallTests.At(c,"W").Act==2000&&!HallTests.At(c,"W").Rapid);HallTests.Put(c,new[]{"W"},t=>{t.Bottom=200;return t;});Ok(N+"and gets its own when changed",f.F[W<<8|8]==0x110&&f.F[W<<8|4]==2000&&f.F[W<<8|0x16]==0&&f.F[W<<8|0x17]==200&&!c.Bad);
  int w=f.Writes;c.ApplySwitches().Wait();Ok(N+"no change, nothing written",f.Writes==w);
  f.Log.Clear();HallTests.Pair(c,"W","S",3);Ok(N+"published pair layout, neutral",f.Log.Any(x=>x.StartsWith("5C0B2C")&&x.Substring(8,22)=="011A160000000000030000")&&!c.Bad&&c.MagBase.Pairs.Count==1&&c.MagBase.Pairs[0].Mode==3);f.Rows[W][9]=f.Rows[S][9]=10;c.Scan().Wait();HallTests.Pair(c,"W","S",0);Ok(N+"its delay is kept",f.Rows[W][8]==0&&f.Rows[W][9]==10&&!c.Bad);
  Drop(c);Ok(N+"pair removed",(f.F[W<<8|8]&15)==0&&(f.F[S<<8|8]&15)==0&&!c.Bad&&c.MagBase.Pairs.Count==0);
  was=new Dictionary<int,int>(f.F);f.NoSave=true;HallTests.Put(c,new[]{"A"},t=>{t.Act=600;return t;});Ok(N+"save refused: put back and reported",c.Bad&&Same(was,f.F));f.NoSave=false;c.ResetSwitches();f.FailAt=f.Writes+1;HallTests.Put(c,new[]{"A"},t=>{t.Act=600;return t;});Ok(N+"write refused: put back and reported",c.Bad&&Same(was,f.F));f.FailAt=-1;c.ResetSwitches();
  // rate
  f.Log.Clear();c.SetRate(8000).Wait();Ok(N+"rate, over a restart",f.Rate==0&&c.Board.Rate==8000&&!c.Bad&&Has(f.Log,"5c0400"+((0x35+0x5C+4+0xFF&255).ToString("x2"))+"5000ffff")&&Same(was,f.F));w=f.Writes;c.SetRate(8000).Wait();Ok(N+"the same rate sends nothing",f.Writes==w);f.StuckRate=true;c.SetRate(500).Wait();Ok(N+"rate not taken is reported",c.Bad&&c.Board.Rate==8000);f.StuckRate=false;
  // light
  var lamp=(byte[])f.Lamp.Clone();f.DropLight=1;HallTests.Light(c,l=>{l.Bright=2;return l;});lamp[38]=2;Ok(N+"brightness changes one byte, also when the first try is dropped",f.Lamp.SequenceEqual(lamp)&&!c.Bad&&!c.LightDirty);
  HallTests.Light(c,l=>{l.Hue=85;return l;});lamp[43]=1;Ok(N+"a colour of the palette is picked, not painted over",f.Lamp.SequenceEqual(lamp)&&!c.Bad);HallTests.Light(c,l=>{l.Hue=30;return l;});Ok(N+"a new colour goes to the used place",f.Lamp[43]==1&&f.Lamp[9]==0&&f.Lamp[11]==255&&f.Lamp[12]==255&&f.Lamp.Take(9).SequenceEqual(lamp.Take(9)));
  HallTests.Light(c,l=>{l.Many=true;return l;});Ok(N+"many colours",f.Lamp[43]==7&&!c.Bad&&c.Board.Lights[0].Many);HallTests.Light(c,l=>{l.Effect=22;return l;});Ok(N+"off keeps the effect",(f.Lamp[37]&1)==0&&f.Lamp[37]==0xC0&&f.Lamp[39]==1&&c.Board.Zones[0].EffectName(c.Board.Lights[0].Effect)=="꺼짐"&&!c.Bad);HallTests.Light(c,l=>{l.Effect=0;l.Many=false;return l;});Ok(N+"plain colour, on again",f.Lamp[37]==0xC1&&f.Lamp[39]==0&&!c.Bad);
  lamp=(byte[])f.Lamp.Clone();f.DropLight=9;HallTests.Light(c,l=>{l.Bright=1;return l;});Ok(N+"light not taken is reported",c.Bad&&f.Lamp.SequenceEqual(lamp));f.DropLight=0;Ok(N+"nothing unknown was sent",f.Bad.Count==0);
  using(var k=new SparkLinkKeys.Link(new SimBus{Keyboard=false,Mouse=false,Fake=f},f.Device)){w=f.Log.Count;Func<int,byte[],bool> no=(cmd,q)=>Throws(()=>k.Ask(cmd,r=>true,q),"Command not allowed");Ok(N+"reset, profile, group fields cannot be sent",no(0,new byte[]{0x11,0xFF,0xFF})&&no(0,new byte[]{0x70,1,0xFF,0xFF})&&no(0x23,new byte[]{1,W,0xFE,0,0})&&(!safe||no(0x23,new byte[]{1,W,0,4,0})&&no(0x23,new byte[]{1,W,1,4,0}))&&no(0x23,new byte[]{1,1,0,4,0})&&no(0x23,new byte[]{1,W,0,1,0xF0})&&no(0x29,new byte[]{1,0,0,0,0,0,0,0,0,0,0,0,0,0,0})&&f.Log.Count==w);}
  var g=new SimSparkLinkKeys(product){Lo=8};c=HallTests.Make(g);Ok(N+"another protocol version is shown, not changed",c.Kb!=null&&c.Board.View&&!c.Def.Safe&&c.Board.Rates.Length==0&&c.Board.Zones.Count==0&&g.Writes==0);var want=c.MagBase.Copy();want.Tunes[0].Act=500;Ok(N+"nor by the driver itself",Throws(()=>c.Mag.Write(new SimBus{Keyboard=false,Mouse=false,Fake=g},g.Device,want,c.MagBase),"키보드 정보 응답 미확인")&&g.Writes==0);
  g=new SimSparkLinkKeys(product){Title="WIN 75 HE"};c=HallTests.Make(g);Ok(N+"another name gets no writes",c.Kb==null&&g.Writes==0&&g.Log.Count<=8&&c.Items[0].Url=="https://magnet.aulastar.com/");
 }


 // ---- assignments ----
 static void Pick(Core c,string label,int layer=0){c.SetLayer(layer);c.Pick(c.Def.Keys.First(k=>k.Label==label));c.ReadKey().Wait();}
 static void Set(Core c,string label,int code,int layer=0){Pick(c,label,layer);c.SetTarget(code);c.WriteKey().Wait();}
 static string Shape(Core c){return string.Join(" ",c.Def.Keys.Select(k=>k.Col+":"+k.X+":"+k.Y+":"+k.W+":"+k.Label));}
 static Dictionary<int,int> With(Dictionary<int,int> a,int at,int v){var b=new Dictionary<int,int>(a);b[at]=v;return b;}
 static bool Equal(Dictionary<int,int> a,Dictionary<int,int> b){return a.Count==b.Count&&a.All(x=>b[x.Key]==x.Value);}

 static void Map(Action<string,bool> Ok,int product){
  bool aula=product==0x1901;string N=(aula?"AULA 1901":"K-001")+" keys: ";const int K=14,Q=20,W=26,S=22,A=4;var f=new SimSparkLinkKeys(product);var c=HallTests.Make(f);int saves=aula?1:0;
  Ok(N+"two layers offered, connecting only reads",c.Board.Remap&&c.Layers==2&&c.Board.Keys is SparkLinkKeys.SparkLinkMap&&f.Writes==0&&f.Bad.Count==0&&!c.Def.Safe);Set(c,"K",58);Ok(N+"nothing sent before the owner allows it",f.Writes==0);c.Trust().Wait();
  var was=new Dictionary<int,int>(f.F);string shape=Shape(c);f.Log.Clear();Set(c,"K",58);var sent=f.Log.Where(x=>x.Substring(4,2)=="23"&&x.Substring(8,2)=="01").ToArray();
  Ok(N+"K to F1: "+(aula?"the padded frame, then the save order":"the published frame byte for byte, no save order"),sent.Length==1&&sent[0].StartsWith(aula?"5C3923ED010E003A00":"5C0523B9010E003A00")&&sent[0].Substring(18).All(x=>x=='0')&&f.Writes==1+saves&&f.Saves==saves);
  Ok(N+"nothing else changed",Equal(f.F,With(was,K<<8,58))&&!c.Bad&&c.Current==58&&c.LabelOf(c.Selected)=="F1");
  c.Scan().Wait();Ok(N+"the drawing stays after a rescan",Shape(c)==shape&&c.LabelOf(c.Def.Keys.First(k=>k.Label=="K"))=="F1");
  HallTests.Put(c,new[]{"K"},t=>{t.Act=700;return t;});Ok(N+"switch settings still find the key",f.F[K<<8|4]==700&&Same(was,f.F,K)&&f.F[K<<8]==58&&!c.Bad);f.F=With(was,K<<8,58);c.Scan().Wait();
  c.UndoKey().Wait();Ok(N+"undo",Equal(f.F,was)&&!c.Bad);Set(c,"K",224);Ok(N+"a modifier",Equal(f.F,With(was,K<<8,224))&&!c.Bad);c.UndoKey().Wait();Ok(N+"undo again",Equal(f.F,was)&&!c.Bad);
  // second layer
  was=new Dictionary<int,int>(f.F);Pick(c,"1",1);Ok(N+"the Fn layer is read",c.Current==58&&c.LabelOf(c.Selected)=="F1");Set(c,"1",76,1);Ok(N+"Fn layer: only that field",Equal(f.F,With(was,30<<8|1,76))&&!c.Bad);c.UndoKey().Wait();Ok(N+"Fn layer: undo",Equal(f.F,was));
  int w=f.Writes;Set(c,"K",76,1);Ok(N+"a see-through place on the Fn layer is left alone",c.Current==1&&f.Writes==w);
  // keys that are not to be changed
  Set(c,"Fn",4);Ok(N+"the Fn key is never overwritten",c.Current==Codes.Fn&&f.Writes==w);Set(c,"Fn",4,1);Ok(N+"nor on its own layer",f.Writes==w);
  f.F[1<<8]=4;Set(c,"Fn",5);Ok(N+"nor when it claims to be a plain key",f.Writes==w&&c.Board.Keys.Get(new SimBus{Keyboard=false,Mouse=false,Fake=f},f.Device,0,1)==Codes.Fn);f.F[1<<8]=was[1<<8];
  if(!aula){foreach(string l in new[]{"AP","RT","Light","Play"}){Set(c,l,4);Ok(N+"its own key "+l+" is not changed",c.Current==Codes.Other&&f.Writes==w&&c.LabelOf(c.Selected)==l);}}
  foreach(int v in new[]{0x10E9,0xF108,0xF310,0xF001,3}){f.F[Q<<8]=v;Set(c,"Q",4);Ok(N+"assignment "+v.ToString("X")+" is not changed",!Codes.Basic(c.Current)&&f.Writes==w);}f.F[Q<<8]=Q;
  foreach(int job in new[]{1,3,4,6,8,9}){f.F[Q<<8|8]=0x10|job;Set(c,"Q",4);Ok(N+"a key with advanced job "+job+" is not changed",c.Current==Codes.Other&&f.Writes==w);}f.F[Q<<8|8]=was[Q<<8|8];
  // pairs address the same keys after a remap, and a paired key is refused
  Set(c,"W",82);HallTests.Pair(c,"W","S",0);Ok(N+"a pair of a remapped key names its place",!c.Bad&&f.Rows[W][1]==W&&f.Rows[W][2]==S&&f.F[W<<8]==82&&c.MagBase.Pairs.Count==1&&f.F[82<<8|8]==was[82<<8|8]);w=f.Writes;Set(c,"W",4);Ok(N+"a paired key is refused",f.Writes==w&&c.Current==Codes.Other);Drop(c);Set(c,"W",W);Ok(N+"and free again without the pair",f.F[W<<8]==W&&!c.Bad);
  // trouble
  was=new Dictionary<int,int>(f.F);foreach(int layer in new[]{0,1}){f.FailAt=f.Writes+1;Set(c,"2",4,layer);Ok(N+"refused: old value, reported, layer "+layer,c.Bad&&Equal(f.F,was));f.FailAt=-1;f.Mute=f.Writes+1;Set(c,"2",4,layer);Ok(N+"unanswered: old value, reported, layer "+layer,c.Bad&&Equal(f.F,was));f.Mute=-1;f.Deaf=31;Set(c,"2",4,layer);Ok(N+"ignored: old value, reported, layer "+layer,c.Bad&&Equal(f.F,was));f.Deaf=-1;}
  if(aula){f.NoSave=true;Set(c,"2",4);Ok(N+"save refused: old value, reported",c.Bad&&Equal(f.F,was));f.NoSave=false;}
  // whole profile
  c.SaveKeyboard().Wait();Set(c,"Q",4);Set(c,"A",Q);Set(c,"3",79,1);Ok(N+"three changes",f.F[Q<<8]==4&&f.F[A<<8]==Q&&f.F[32<<8|1]==79);c.RestoreKeyboard().Wait();Ok(N+"restore puts all back",Equal(f.F,was)&&!c.Bad&&f.Bad.Count==0);
  // a keymap that cannot be read
  var g=new SimSparkLinkKeys(product);foreach(int k in g.F.Keys.Where(k=>(k&255)==1).ToArray())g.F.Remove(k);c=HallTests.Make(g);Ok(N+"an unreadable keymap leaves the rest working",c.Kb!=null&&!c.Board.Remap&&c.Layers==1&&c.Mag!=null);HallTests.Put(c,new[]{"W"},t=>{t.Act=500;return t;});Ok(N+"and switches can be changed",g.F[W<<8|4]==500&&!c.Bad);
 }
 static void NoMap(Action<string,bool> Ok){
  var f=new SimSparkLinkKeys(0x1902);var c=HallTests.Make(f);f.Log.Clear();Set(c,"K",58);Ok("AULA 1902 keys: not offered, because the app would not ask first and no source tried it",c.Kb!=null&&c.Def.Safe&&!c.Board.Remap&&c.Board.Keys==null&&c.Layers==1&&f.Writes==0);
  c=HallTests.Make(new SimSparkLinkKeys(0x1901){Lo=8});Ok("AULA 1901 keys: not offered for another protocol version",c.Board.View&&!c.Board.Remap&&c.Board.Keys==null);
 }
 static void EpoMap(Action<string,bool> Ok){
  const string N="G84 HE keys: ";const int Caps=3,W=14;var f=new SimSparkLinkEpoKeys();var c=HallTests.Make(f);Func<byte[][]> all=()=>f.Keys.Select(x=>(byte[])x.Clone()).ToArray();Func<byte[][],bool> same=x=>x.Select((p,i)=>p.SequenceEqual(f.Keys[i])).All(b=>b);
  Ok(N+"base layer offered, connecting only reads",c.Board.Remap&&c.Layers==1&&f.Writes==0&&f.Bad.Count==0&&Has(f.Log,"840000000000007b")&&Has(f.Log,"8a01ff0000000075"));Ok(N+"every key says what the drawing says",c.Def.Keys.All(k=>k.Label=="Fn"||c.Board.Keys.Get(new SimBus{Keyboard=false,Mouse=false,Fake=f},f.Device,0,k.Col)==f.Keys[1][k.Col*4+2])&&c.LabelOf(c.Def.Keys.First(k=>k.Label=="W"))=="W");
  Set(c,"W",4);Ok(N+"nothing sent before the owner allows it",f.Writes==0);c.Trust().Wait();string shape=Shape(c);var was=all();f.Log.Clear();Set(c,"Caps",41);
  Ok(N+"Caps to Esc: published write frame without its modifier",f.Log.Any(x=>x=="0A010300000100F000002900")&&f.Writes==1);was[1][Caps*4+2]=41;Ok(N+"one byte of the active profile, others untouched",same(was)&&!c.Bad&&c.Current==41);
  c.Scan().Wait();Ok(N+"the drawing stays after a rescan",Shape(c)==shape&&c.LabelOf(c.Def.Keys.First(k=>k.Label=="Caps"))=="Esc");HallTests.Put(c,new[]{"Caps"},t=>{t.Act=900;return t;});Ok(N+"switch settings still find the key",f.T[0][Caps*2]==90&&!c.Bad);
  Set(c,"Caps",224);Ok(N+"a modifier",f.Keys[1][Caps*4+1]==0&&f.Keys[1][Caps*4+2]==224&&!c.Bad);c.UndoKey().Wait();Ok(N+"undo",same(was)&&!c.Bad);
  int w=f.Writes;Set(c,"Fn",4);Ok(N+"the Fn key is never overwritten",f.Writes==w&&c.Current==Codes.Fn);f.Keys[1][71*4]=f.Keys[1][71*4+1]=0;f.Keys[1][71*4+2]=4;Set(c,"Fn",5);Ok(N+"nor when it claims to be a plain key",f.Writes==w);Array.Copy(was[1],71*4,f.Keys[1],71*4,4);
  foreach(string e in new[]{"00012900","00E00000","0300E900","01000100","0A000100","09000100","00E0E129","0000F000"}){SimSparkLinkKeys.Hex(e).CopyTo(f.Keys[1],W*4);Set(c,"W",4);Ok(N+"entry "+e+" is not changed",f.Writes==w&&c.Current==Codes.Other);}Array.Copy(was[1],W*4,f.Keys[1],W*4,4);
  foreach(int job in new[]{2,3,4,5,7}){f.T[7][W]=(byte)(0x80|job);Set(c,"W",4);Ok(N+"a key with advanced job "+job+" is not changed",f.Writes==w&&c.Current==Codes.Other);}f.T[7][W]=0x80;Set(c,"W",82);Ok(N+"rapid trigger alone does not matter",f.Keys[1][W*4+2]==82&&f.T[7][W]==0x80&&!c.Bad);c.UndoKey().Wait();
  c.Scan().Wait();HallTests.Pair(c,"A","D",0);w=f.Writes;Set(c,"A",5);Ok(N+"a paired key is refused",f.Writes==w);Drop(c);
  f.FailAt=f.Writes+1;Set(c,"W",4);Ok(N+"refused: old value, reported",c.Bad&&same(was));f.FailAt=-1;f.Deaf=W;Set(c,"W",4);Ok(N+"ignored: old value, reported",c.Bad&&same(was));f.Deaf=-1;
  c.SaveKeyboard().Wait();Set(c,"W",4);Set(c,"A",26);c.RestoreKeyboard().Wait();Ok(N+"restore puts all back",same(was)&&!c.Bad&&f.Bad.Count==0);
  f=new SimSparkLinkEpoKeys{Profile=9};c=HallTests.Make(f);Ok(N+"an unreadable keymap leaves the rest working",c.Kb!=null&&!c.Board.Remap&&c.Mag!=null);HallTests.Put(c,new[]{"W"},t=>{t.Act=500;return t;});Ok(N+"and switches can be changed",f.T[0][W*2]==50&&!c.Bad);
  using(var k=new SparkLinkEpoKeys.Link(new SimBus{Keyboard=false,Mouse=false,Fake=f},f.Device)){w=f.Log.Count;Func<byte[],bool> no=q=>Throws(()=>k.Send(q),"Command not allowed");Ok(N+"the Fn key, Fn layers, other levels and profile changes cannot be sent",no(new byte[]{0x0A,0,71,0,0,1,0,0,0,0,4,0})&&no(new byte[]{0x0A,0,14,0,0,1,1,0,0,0,4,0})&&no(new byte[]{0x0A,0,14,0,0,1,0,0,1,0,4,0})&&no(new byte[]{0x0A,4,14,0,0,1,0,0,0,0,4,0})&&no(new byte[]{0x10,0,0,14,0,0,0,0,0,0,82,0})&&no(new byte[]{4,2})&&f.Log.Count==w);}
 }

 static void Epo(Action<string,bool> Ok){
  const string N="G84 HE: ";var f=new SimSparkLinkEpoKeys();var c=HallTests.Make(f);
  var sa=new SimRongYuanKeys(4134){Vid=0x39AB,Pid=0x9016,Precision=0};sa.Fill(200);var ak=HallTests.Make(sa);Ok(N+"an Akko on the same USB number goes to its own driver",ak.Kb!=null&&ak.Def.Name.StartsWith("Akko")&&ak.Mag!=null);
  Ok(N+"found, 88 keys, asks first",c.Kb!=null&&c.Def.Name=="Epomaker G84 HE"&&c.Def.Keys.Count==SlotCount&&!c.Def.Safe&&!c.Trusted&&c.Def.Keys.Any(k=>k.Label=="Yen")&&f.Writes==0&&f.Bad.Count==0);
  Ok(N+"published questions byte for byte",new[]{"8f00000000000070","e500010000000019","e507010000000012","e502010000000017","e5fb01000000001e","830000000000007c","8700000000000078"}.All(x=>Has(f.Log,x)));
  Ok(N+"values, rate, light",HallTests.At(c,"W").Act==1500&&HallTests.At(c,"W").Bottom==50&&HallTests.At(c,"W").Down==300&&c.Board.Rate==1000&&c.Board.Lights[0].Effect==1&&c.Board.Lights[0].Speed==2&&!c.Board.Lights[0].Many);
  c.MarkAll(new[]{HallTests.Key(c,"W")});c.EditTune(t=>{t.Act=500;return t;});c.ApplySwitches().Wait();Ok(N+"nothing sent before that",f.Writes==0);c.ResetSwitches();
  var was=f.T.ToDictionary(x=>x.Key,x=>(byte[])x.Value.Clone());f.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Act=500;t.Rapid=true;t.Down=100;t.Up=150;t.Bottom=70;t.Top=200;return t;});
  Ok(N+"published first write, the rest in place",f.Log.Any(x=>x.StartsWith("6500000E0000008C32"))&&f.Log.Any(x=>x.StartsWith("6502000E0000008A0A"))&&f.Log.Any(x=>x.StartsWith("6507000E")&&x.Substring(16,2)=="80")&&f.T[251][14]==20&&f.T[6][28]==7&&f.T[3][28]==15);
  Ok(N+"one save at the end, others untouched",f.Saves==1&&f.Log.Last(x=>x.StartsWith("65")).Substring(8,2)=="01"&&f.T.All(x=>x.Value.Where((b,i)=>(x.Value.Length==256?i/2:i)!=14).SequenceEqual(was[x.Key].Where((b,i)=>(x.Value.Length==256?i/2:i)!=14)))&&f.T.All(x=>f.Flash[x.Key].SequenceEqual(x.Value))&&!c.Bad&&!c.MagDirty);
  int w=f.Writes;c.ApplySwitches().Wait();Ok(N+"no change, nothing written",f.Writes==w);f.Busy=2;c.Scan().Wait();Ok(N+"a busy keyboard is asked again",c.Kb!=null&&HallTests.At(c,"W").Act==500);
  f.Log.Clear();HallTests.Pair(c,"A","D",0);Ok(N+"pair, published partner frames",f.Log.Any(x=>x.StartsWith("650900090000008815"))&&f.Log.Any(x=>x.StartsWith("65090015"))&&f.T[7][9]==7&&f.T[7][21]==7&&!c.Bad&&c.MagBase.Pairs.Count==1);
  HallTests.Pair(c,"D","A",0);Ok(N+"the same pair the other way round",!c.Bad&&c.MagBase.Pairs.Count==1);HallTests.Put(c,new[]{"A"},t=>{t.Rapid=true;return t;});Ok(N+"rapid trigger on a paired key",f.T[7][9]==0x87&&!c.Bad);Drop(c);Ok(N+"pair removed, rapid trigger kept",f.T[7][9]==0x80&&f.T[7][21]==0&&!c.Bad&&c.MagBase.Pairs.Count==0);
  f.T[7][8]=2;c.Scan().Wait();w=f.Writes;HallTests.Pair(c,"Q","E",0);Ok(N+"a key with another job is refused",c.Bad&&f.Writes==w&&f.T[7][8]==2);c.ResetSwitches();
  was=f.T.ToDictionary(x=>x.Key,x=>(byte[])x.Value.Clone());foreach(bool deaf in new[]{true,false}){if(deaf)f.Deaf=15;else f.FailAt=f.Writes+2;HallTests.Put(c,new[]{"A","S"},t=>{t.Act=900;return t;});Ok(N+(deaf?"a key that does not take it":"a failed write")+": put back, saved, reported",c.Bad&&f.T.All(x=>x.Value.SequenceEqual(was[x.Key])&&f.Flash[x.Key].SequenceEqual(x.Value)));f.Deaf=f.FailAt=-1;c.ResetSwitches();}
  f.Log.Clear();c.SetRate(8000).Wait();Ok(N+"rate, published frame",f.Rate==0&&!c.Bad&&c.Board.Rate==8000&&Has(f.Log.Select(x=>x).ToList(),"03000000000000fc"));
  f.Log.Clear();HallTests.Light(c,l=>{l.Bright=3;return l;});Ok(N+"brightness changes one byte",f.Lamp.SequenceEqual(new byte[]{1,2,3,0x27,0x11,0x22,0x33})&&!c.Bad&&!c.LightDirty);HallTests.Light(c,l=>{l.Hue=0;l.Sat=0;l.Speed=4;return l;});Ok(N+"white is sent its way",f.Lamp.SequenceEqual(new byte[]{1,0,3,0x27,250,255,250})&&!c.Bad&&!c.LightDirty);
  HallTests.Light(c,l=>{l.Effect=4;l.Many=true;return l;});Ok(N+"wave in many colours",f.Lamp[0]==4&&f.Lamp[3]==8&&!c.Bad);var lamp=(byte[])f.Lamp.Clone();f.StuckLight=true;HallTests.Light(c,l=>{l.Bright=1;return l;});Ok(N+"light not taken is reported",c.Bad&&f.Lamp.SequenceEqual(lamp));
  using(var k=new SparkLinkEpoKeys.Link(new SimBus{Keyboard=false,Mouse=false,Fake=f},f.Device)){w=f.Log.Count;Func<byte[],bool> no=q=>Throws(()=>k.Send(q),"Command not allowed");Ok(N+"reset, loader, switch type, keymap cannot be sent",no(new byte[]{1})&&no(new byte[]{0x7F})&&no(new byte[]{0xAC})&&no(new byte[]{0xF8})&&no(new byte[]{0x0A,0,0})&&no(new byte[]{0x65,252,0,0,0,0,0,0,1,0})&&f.Log.Count==w);}
  Ok(N+"nothing unknown was sent",f.Bad.Count==0);var g=new SimSparkLinkEpoKeys{Id=1234};c=HallTests.Make(g);Ok(N+"another device id gets no writes",c.Kb==null&&g.Writes==0&&g.Log.All(x=>x.StartsWith("8F")));
 }
 const int SlotCount=88;
}
