// Magnetic keyboards, lighting and polling rate, against simulated devices that follow the published byte layouts.
using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Threading.Tasks;using Hayen;
static class BoardTests{
 static Func<Tune,Tune> T(Func<Tune,Tune> f){return f;}
 public static void Run(Action<string,bool> Ok,string root){
  string dir=Path.Combine(root,"boards");bool say=true;int asked=0;string text="";Func<IBus,Core> make=x=>{var k=new Core(x,dir);k.Catalog.Online=()=>false;k.Ask=(h,t,yes)=>{asked++;text=t;return Task.FromResult(say);};k.Scan().Wait();return k;};
  Func<Core,string,int> key=(k,s)=>Magnet.Id(k.Def.Keys.First(x=>x.Label==s));Func<byte[],int,int> w=(a,i)=>a[i]|a[i+1]<<8;

  // MAD 60 V2 (FGG)
  var f=new SimFgg.State();var b=new SimBus{Keyboard=false,Mouse=false,Fgg=f};var c=make(b);
  Ok("FGG: found, 61 keys drawn from its own keymap",c.Kb!=null&&c.Def.Keys.Count==61&&c.Def.Units==15&&c.Def.Height==5&&c.Def.Name=="MAD 60 V2");
  Ok("FGG: published read frame",f.Log[0]=="06-12-00-00-38-4A-00-00-00-00-00-00-00-00-00-00");
  Ok("FGG: connecting only reads",f.Log.All(x=>new[]{"12","14","16","17","33","38","3A"}.Contains(x.Substring(3,2))));
  Ok("FGG: rate, light and switches read",c.Board.Rate==1000&&c.Board.Rates.Length==4&&c.Board.Lights[0].Bright==3&&c.Board.Lights[0].Speed==2&&c.Board.Lights[0].Many&&c.MagBase.Tunes.All(t=>t.Act==1500&&t.Rel==1500&&t.Down==1000&&t.Up==1000&&!t.Rapid&&t.Bottom==300&&t.Top==100));
  Ok("FGG: limits come from the keyboard",c.Mag.MaxAct==3400&&c.Mag.MinAct==100&&c.Mag.MaxDead==1000&&c.Mag.RtStep==20&&c.Mag.HasTop&&c.Mag.HasRelease);
  var before=f.Area.ToDictionary(x=>x.Key,x=>(byte[])x.Value.Clone());c.EditTune(t=>{t.Act=400;return t;});Ok("FGG: nothing marked, nothing edited",!c.MagDirty);
  c.MarkAll(new[]{key(c,"W")});c.EditTune(t=>{t.Act=400;t.Rel=200;t.Rapid=true;t.Down=t.Up=213;t.Bottom=50;return t;});Ok("FGG: values snap to the grid",c.Shown.Down==220&&c.Shown.Act==400&&c.Shown.Bottom==50);
  c.EditTune(t=>{t.Down=t.Up=200;return t;});say=false;f.Log.Clear();c.ApplySwitches().Wait();Ok("FGG: cancel writes nothing",f.Log.Count==0&&c.MagDirty);say=true;c.ApplySwitches().Wait();
  int o=16*12;var tr=f.Area[0x38];Ok("FGG: W matches the documented example",BitConverter.ToString(tr,o,10)=="90-01-C8-00-C8-40-C8-00-32-10"&&!c.MagDirty&&!c.Bad);
  Ok("FGG: no other key changed",Enumerable.Range(0,1536).All(i=>i>=o&&i<o+12||tr[i]==before[0x38][i]));Ok("FGG: ready-made preset switched to custom, rest of settings kept",f.Area[0x14][58]==0&&Enumerable.Range(0,64).All(i=>i==58||f.Area[0x14][i]==before[0x14][i]));Ok("FGG: backup written first",File.Exists(Path.Combine(dir,"switches-28e93256-before.json")));
  c.EditTune(t=>{t.Act=3400;t.Bottom=1000;t.Rel=9000;return t;});Ok("FGG: press + dead zone stays inside the travel",c.Shown.Act==2400&&c.Shown.Rel==2400);c.ResetSwitches();Ok("reset returns to the keyboard's values",!c.MagDirty);
  c.AddPair(key(c,"A"),key(c,"D"),0);c.ApplySwitches().Wait();Ok("FGG: SOCD record matches the documented example",BitConverter.ToString(f.Area[0x3A],0,8)=="83-06-1D-01-04-1F-01-07"&&f.Area[0x17][29*3]==0x83&&f.Area[0x17][31*3]==0x83&&c.MagBase.Pairs.Count==1&&!c.Bad);
  c.MarkAll(new int[0]);c.Mark(c.Def.Keys.First(x=>x.Label=="W"),true);c.Mark(c.Def.Keys.First(x=>x.Label=="S"),true);c.AddPair(1);c.ApplySwitches().Wait();Ok("FGG: second pair, both keys point at it",f.Area[0x3A][8]==0x83&&f.Area[0x3A][9]==0x16&&w(f.Area[0x17],16*3+1)==8&&w(f.Area[0x17],30*3+1)==8);
  c.DropPair(c.MagDraft.Pairs.First(p=>p.Uses(key(c,"A"))));c.ApplySwitches().Wait();Ok("FGG: removed pair frees its keys and the other moves up",f.Area[0x17][29*3]==0x10&&f.Area[0x17][29*3+2]==4&&f.Area[0x3A][0]==0x83&&f.Area[0x3A][1]==0x16&&f.Area[0x3A][8]==0&&w(f.Area[0x17],16*3+1)==0&&c.MagBase.Pairs.Count==1&&!c.Bad);
  // another advanced key made with the maker's software must survive
  new byte[]{0x81,6,100,0,1,41,1,57}.CopyTo(f.Area[0x3A],8);f.Area[0x17][28*3]=0x81;f.Area[0x17][28*3+1]=8;f.Area[0x17][28*3+2]=0;c.Scan().Wait();c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();Ok("FGG: foreign advanced key moved, not lost",f.Area[0x3A][0]==0x81&&f.Area[0x3A][5]==41&&w(f.Area[0x17],28*3+1)==0&&f.Area[0x17][28*3]==0x81&&!c.Bad);
  c.AddPair(key(c,"Caps"),key(c,"A"),0);c.ApplySwitches().Wait();Ok("FGG: key with another job refused",c.Bad&&f.Area[0x17][28*3]==0x81&&f.Area[0x17][29*3]==0x10);
  c.ResetSwitches();c.AddPair(key(c,"A"),key(c,"D"),0);var adv=(byte[])f.Area[0x3A].Clone();f.FailAt=0x18;c.ApplySwitches().Wait();Ok("FGG: failure half way puts both areas back",c.Bad&&f.Area[0x3A].SequenceEqual(adv)&&f.Area[0x17][29*3]==0x10&&c.MagBase.Pairs.Count==0);
  f.Area[0x38][0]=0x90;f.Area[0x38][1]=1;c.MarkAll(new[]{key(c,"Q")});c.EditTune(t=>{t.Act=1000;return t;});c.ApplySwitches().Wait();Ok("FGG: changed elsewhere, so read again and not written",c.Bad&&c.MagBase.Tunes[0].Act==400&&!c.MagDirty);
  c.SaveSwitches();c.MarkAll(new[]{key(c,"Q")});c.EditTune(t=>{t.Act=900;return t;});c.ApplySwitches().Wait();c.LoadSwitches();Ok("FGG: saved profile loads as a draft",c.MagDirty&&c.MagDraft.Tunes[c.MagDraft.Find(key(c,"Q"))].Act==1500);c.ResetSwitches();
  c.SetRate(8000).Wait();Ok("FGG: 8000 Hz written and checked",f.Area[0x14][45]==0&&c.Board.Rate==8000&&text.Contains("8,000"));
  c.EditLight(l=>{l.Effect=10;l.Bright=1;l.Speed=3;l.Many=false;l.Hue=170;l.Sat=255;return l;});asked=0;c.ApplyLight().Wait();var fn=f.Area[0x14];Ok("FGG: light bytes, speed reversed, blue",fn[1]==10&&fn[2]==1&&fn[3]==1&&fn[5]==0&&fn[6]==0&&fn[8]>250&&!c.LightDirty&&asked==0&&!c.Bad);
  c.EditLight(l=>{l.Bright=2;return l;});var rgb=fn.Skip(6).Take(3).ToArray();c.ApplyLight().Wait();Ok("FGG: colour untouched when only brightness changes",f.Area[0x14].Skip(6).Take(3).SequenceEqual(rgb)&&f.Area[0x14][2]==2);
  c.Pick(c.Def.Keys.First(x=>x.Label=="Q"));c.ReadKey().Wait();c.SetTarget(224);c.WriteKey().Wait();Ok("FGG: key remap to Left Ctrl",BitConverter.ToString(f.Area[0x17],45,3)=="10-01-00"&&c.LabelOf(c.Selected)=="Ctrl");c.UndoKey().Wait();Ok("FGG: undo",BitConverter.ToString(f.Area[0x17],45,3)=="10-00-14");
  Ok("FGG: Fn cannot be replaced",c.LabelOf(c.Def.Keys.First(x=>x.Label=="Fn"))=="Fn"&&!Codes.Basic(Keys.Get(new Board(),b,c.Kb,0,0,60)));bool locked=false;try{f.Area[0x33][54*3]=0x10;f.Area[0x33][54*3+2]=4;Keys.Set(new Board(),b,c.Kb,1,0,54,5);}catch(Exception e){locked=e.Message.Contains("잠근");}Ok("FGG: locked Fn key refused",locked);
  Ok("FGG: reset, calibration and firmware commands never sent",f.Log.All(x=>new[]{"12","14","15","16","17","18","33","34","35","38","39","3A","3B"}.Contains(x.Substring(3,2))));
  f.Area[0x12][2]=0x99;c.Scan().Wait();Ok("FGG: wrong identity gets nothing",c.Kb==null&&c.Items.Count==1&&!c.Items[0].Ready);

  var lim=new Fgg{Step=100,MinAct=100,MaxAct=4000,RtStep=100,MinRt=100,MaxRt=2000};Ok("smallest rapid trigger step can be chosen",lim.Snap(new Tune{Act=1000,Down=100,Up=0}).Down==100&&lim.Snap(new Tune{Act=1000,Down=100,Up=0}).Up==100);

  // Keychron HE
  b=new SimBus{Mouse=false};b.Become("Keychron K2 HE",0x3434,0x0E20,6,16);b.Analog=new SimKeychron(6,16);
  string rows=string.Join(",",Enumerable.Range(0,6).Select(r=>"["+string.Join(",",Enumerable.Range(0,16).Select(k=>"\""+r+","+k+"\""))+"]"));
  File.WriteAllText(Path.Combine(root,"k2.json"),"{\"name\":\"Keychron K2 HE\",\"vendorId\":\"0x3434\",\"productId\":\"0x0E20\",\"menus\":[{\"label\":\"Lighting\",\"content\":[{\"label\":\"Backlight\",\"content\":[{\"label\":\"Brightness\",\"type\":\"range\",\"options\":[0,255],\"content\":[\"id_qmk_rgb_matrix_brightness\",3,1]},{\"label\":\"Effect\",\"type\":\"dropdown\",\"content\":[\"id_qmk_rgb_matrix_effect\",3,2],\"options\":[[\"None\",0],[\"Solid Color\",1],[\"Breathing\",2]]},{\"label\":\"Color\",\"type\":\"color\",\"content\":[\"id_qmk_rgb_matrix_color\",3,4]}]}]}],\"matrix\":{\"rows\":6,\"cols\":16},\"layouts\":{\"keymap\":["+rows+"]}}");
  c=make(b);c.AddKeyboard(Path.Combine(root,"k2.json")).Wait();Ok("Keychron HE: profile read",c.Kb!=null&&c.Mag is Keychron&&c.MagBase.Tunes.Length==96&&c.MagBase.Tunes.All(t=>t.Act==2000&&t.Down==400&&!t.Rapid));
  Ok("Keychron: rate shown because the firmware offers it",c.Board.Rate==1000&&c.Board.Rates.SequenceEqual(new[]{1000,2000,4000,8000}));Ok("maker's effect list used",c.Board.Zones.Count==1&&c.Board.Zones[0].Effects.SequenceEqual(new[]{"None","Solid Color","Breathing"})&&!c.Board.Zones[0].HasSpeed&&c.Board.Zones[0].HasColour);
  int W=2<<8|2,A=3<<8|1,D=3<<8|3;c.MarkAll(new[]{W,A});c.EditTune(t=>{t.Act=1200;t.Rapid=true;t.Down=200;t.Up=300;return t;});c.ApplySwitches().Wait();Ok("Keychron: needs the owner's OK first",c.MagDirty&&BitConverter.ToUInt32(b.Analog.Live,4*(1+2*16+2))==0);
  c.Trust().Wait();c.ApplySwitches().Wait();uint raw=BitConverter.ToUInt32(b.Analog.Live,4*(1+2*16+2));Ok("Keychron: packed value",raw==(2u|12u<<2|2u<<8|3u<<14)&&!c.MagDirty&&!c.Bad);Ok("Keychron: other keys keep following the global value",BitConverter.ToUInt32(b.Analog.Live,4)==0);Ok("Keychron: saved to the keyboard",b.Analog.Saved.SequenceEqual(b.Analog.Live));
  int at=4*97+19*20;new byte[]{3|5<<3,4|6<<3,2}.CopyTo(b.Analog.Live,at+6);c.Scan().Wait();c.AddPair(A,D,0);c.ApplySwitches().Wait();Ok("Keychron: SOCD in a free slot",b.Analog.Live[at]==(3|1<<3)&&b.Analog.Live[at+1]==(3|3<<3)&&b.Analog.Live[at+2]==3&&!c.Bad);Ok("Keychron: existing pair keeps slot and exact type",b.Analog.Live[at+8]==2&&c.MagBase.Pairs.Count==2);
  c.DropPair(c.MagDraft.Pairs.First(p=>p.Uses(A)));c.ApplySwitches().Wait();Ok("Keychron: SOCD removed",b.Analog.Live[at+2]==0&&b.Analog.Live[at+8]==2);c.SetRate(4000).Wait();Ok("Keychron: rate set",b.Analog.Rate==1&&c.Board.Rate==4000);
  c.EditLight(l=>{l.Effect=2;l.Hue=10;return l;});c.ApplyLight().Wait();Ok("VIA light: written, saved, read back",b.Lamp[3][2]==2&&b.Lamp[3][4]==10&&b.Lit==1&&!c.LightDirty);

  // ordinary VIA keyboards
  b=new SimBus{Mouse=false};c=make(b);Ok("QK61: light found by asking, no rate and no switch page",c.Board.Zones.Count==1&&c.Board.Zones[0].Effects==null&&c.Board.Rates.Length==0&&c.Mag==null&&!b.Log.Any(x=>x.StartsWith("OUT 00-A")));
  Ok("asking about light only reads",!b.Log.Any(x=>x.StartsWith("OUT 00-07")||x.StartsWith("OUT 00-09")||x.StartsWith("OUT 00-05")));
  c.EditLight(l=>{l.Effect=200;return l;});c.ApplyLight().Wait();Ok("firmware picks the nearest effect, shown as it is",c.Board.Lights[0].Effect==22&&!c.LightDirty&&!c.Bad);
  b.Lamp.Clear();c.Scan().Wait();Ok("no light channel, no light",c.Board.Zones.Count==0);
  var z=ViaZone.Find(b,c.Kb,Definition.Load(File.ReadAllText("assets/qk61.json").Replace("\"matrix\"","\"lighting\":\"qmk_backlight_rgblight\",\"matrix\"")),9);Ok("older VIA: both kinds listed",z.Count==2&&z[0].Name=="백라이트"&&!z[0].HasColour&&z[1].HasColour);
  Ok("colour round trip",new[]{0,30,85,128,170,213,240}.All(h=>{int h2,s2;var m=Tint.Mix(h,200);Tint.Split(m[0],m[1],m[2],out h2,out s2);return Math.Abs(h2-h)<=1&&Math.Abs(s2-200)<=1;}));

  // DrunkDeer
  var e2=new SimDeer.State();b=new SimBus{Keyboard=false,Mouse=false,Deer=e2};c=make(b);Ok("DrunkDeer A75: found, only asked who it is",c.Kb!=null&&c.Def.Name=="DrunkDeer A75"&&c.Def.Keys.Count==82&&e2.Log.All(x=>x.StartsWith("A0-02-00-00"))&&!c.Board.Remap);Ok("DrunkDeer: honest about unknown values",!c.MagKnown&&c.MagDirty);
  c.Trust().Wait();say=false;c.ApplySwitches().Wait();Ok("DrunkDeer: warning before replacing unknown values",text.Contains("읽을 수 없습니다")&&e2.Log.All(x=>x.StartsWith("A0")));say=true;
  c.MarkAll(new[]{key(c,"W")});c.EditTune(t=>{t.Act=1200;t.Down=200;t.Up=400;t.Rapid=true;return t;});Ok("DrunkDeer: rapid trigger is one switch for all keys",c.MagDraft.Tunes.All(t=>t.Rapid));c.AddPair(key(c,"A"),key(c,"D"),0);c.ApplySwitches().Wait();
  Ok("DrunkDeer: depths in 0.1 mm",e2.Depth[0][44]==12&&e2.Depth[1][44]==2&&e2.Depth[2][44]==4&&e2.Depth[0][64]==20&&!c.Bad);Ok("DrunkDeer: rapid and last win on, turbo and matching kept",e2.Rapid==1&&e2.Win==1&&e2.Turbo==1&&e2.Match==1&&e2.Dual==0);Ok("DrunkDeer: pair in both directions",BitConverter.ToString(e2.Pairs)=="40-42-00-00-42-40-00-00");
  c=make(b);Ok("DrunkDeer: last sent values remembered",c.MagKnown&&!c.MagDirty&&c.MagBase.Pairs.Count==1&&c.MagBase.Tunes[c.MagBase.Find(key(c,"W"))].Act==1200);
  e2=new SimDeer.State{Model=new byte[]{0x0B,4,4},Firmware=2};b=new SimBus{Keyboard=false,Mouse=false,Deer=e2};c=make(b);Ok("DrunkDeer A75 Ultra: depths read, pages out of order",c.MagKnown&&c.MagBase.Tunes.All(t=>t.Act==2000&&t.Down==300));c.Trust().Wait();c.MarkAll(new[]{key(c,"W")});c.EditTune(t=>{t.Act=1510;return t;});c.ApplySwitches().Wait();Ok("DrunkDeer A75 Ultra: written and read back",e2.Fine[0][44]==302&&e2.Fine[0][43]==400&&!c.MagDirty&&!c.Bad);
  e2.Model=new byte[]{0x0B,9,9};c.Scan().Wait();Ok("DrunkDeer: unknown model refused, official page offered",c.Kb==null&&c.Items[0].Url!=null&&!c.Items[0].Ready);
 }}
