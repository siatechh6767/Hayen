// Wooting against SimWootingKeys, which checks every frame itself (Bad counts wrong ones).
using System;using System.Collections.Generic;using System.Linq;using Hayen;
static class WootingHallTests{
 static Device D(int product,int page){return new Device{Path="w",Vendor=0x31E3,Product=product,Page=page,Usage=1,Input=2047,Output=2047,Feature=8};}
 public static readonly Device[] Devices={D(0x1312,0xFF55),D(0x1322,0xFF55),D(0x1342,0xFF55),D(0x1400,0xFF55),D(0x1300,0x1337)};
 static byte[] H(string s){return SimWootingKeys.Hex(s);}
 static string Hx(byte[] b){return BitConverter.ToString(b).Replace("-","");}
 static List<string> Out(SimWootingKeys s){return s.Log.Where(x=>x[0]=='O').Select(x=>x.Substring(1).Replace("-","")).ToList();}
 static bool Quiet(SimWootingKeys s){return Out(s).Count==0&&!s.Log.Contains("F08")&&!s.Log.Contains("F35");}
 public static void Run(Action<string,bool> Ok){
  var s=new SimWootingKeys();var c=HallTests.Make(s);var f=s.Flash[0];
  Ok("Wooting: 60HE found, 61 keys drawn",c.Kb!=null&&c.Def.Name=="Wooting 60HE"&&c.Def.Keys.Count==61&&c.Def.Units==15&&c.Def.Height==5&&c.Def.Safe&&!c.Board.View&&!c.Board.Remap);
  Ok("Wooting: connecting only reads",Quiet(s)&&s.Bad==0&&s.Log.All(x=>new[]{"F01","F0B","F13","F23","F24","F27","F31","F32","F34","F3D"}.Contains(x)));
  Ok("Wooting: values read",c.MagBase.Tunes.All(t=>t.Act==1500&&t.Rapid&&t.Down==300&&t.Up==300)&&c.Board.Lights[0].Bright==255&&c.Board.Rates.Length==0);
  Ok("Wooting: matrix numbers",HallTests.Key(c,"Esc")==0x20&&HallTests.Key(c,"A")==0x61&&HallTests.Key(c,"Fn")==0xAD&&HallTests.Key(c,"Space")==0xA6);
  // published frames: two keys at 0.30 mm, both stored in slot 0
  s.Log.Clear();HallTests.Put(c,new[]{"Esc","Fn"},t=>{t.Act=300;return t;});var o=Out(s);
  Ok("Wooting: actuation frame matches the capture",o.Count==2&&o[1]=="01D1DA15010E00220C08A080B4A60408AD81B4A604"&&o[0]=="01D1DA15000E00220C08A080B4A60408AD81B4A604"&&!c.Bad&&s.Bad==0);
  Ok("Wooting: other keys and areas untouched",HallTests.At(c,"Esc").Act==300&&c.MagBase.Tunes.Count(t=>t.Act==300)==2&&Hx(f[39])=="0A140880B0011001180120CD89012800300238014800"&&f[61].Length==0&&s.Flash[1][49].Length==0);
  HallTests.Put(c,new[]{"Esc","Fn"},t=>{t.Act=1500;return t;});Ok("Wooting: back to the profile value empties the list",f[49].Length==0&&s.Ram[49].Length==0&&!c.Bad);
  s.Log.Clear();c.ApplySwitches().Wait();Ok("Wooting: no change writes nothing",s.Log.Count==0);
  c.MarkAll(new[]{HallTests.Key(c,"W")});c.EditTune(t=>{t.Act=700;return t;});c.Ask=(h,t,x)=>System.Threading.Tasks.Task.FromResult(false);c.ApplySwitches().Wait();Ok("Wooting: cancel writes nothing",s.Log.Count==0&&c.MagDirty);c.ResetSwitches();c.Ask=(h,t,x)=>System.Threading.Tasks.Task.FromResult(true);
  // all keys: the profile itself changes; published example of the profile message
  s.Log.Clear();c.MarkAll(c.MagBase.Ids);c.EditTune(t=>{t.Act=2000;return t;});c.ApplySwitches().Wait();o=Out(s);
  Ok("Wooting: all keys go into the profile, group list first, running then stored",f[49].Length==0&&Hx(f[39])=="0A140880C0011001180120CD89012800300238014800"&&o.Select(x=>x.Substring(6,4)).SequenceEqual(new[]{"1D00","1100","1500","1D01","1101","1501"})&&!c.Bad);
  // rapid trigger: live 60HE+ round trip
  f[61]=H("0A0D0A0320AD01120608B386011801");c.Scan().Wait();Ok("Wooting: published group list read",HallTests.At(c,"Esc").Down==200&&HallTests.At(c,"Fn").Up==200&&HallTests.At(c,"Q").Down==300);
  s.Log.Clear();HallTests.Put(c,new[]{"Esc"},t=>{t.Down=t.Up=100;return t;});o=Out(s);
  Ok("Wooting: rapid trigger frame matches the capture",o.Contains("01D1DA1D0119000A0B08AD01120608B3860118010A0A082012060 89A83011801".Replace(" ",""))&&HallTests.At(c,"Esc").Down==100&&!c.Bad&&s.Bad==0);
  Ok("Wooting: profile kept while groups change",Hx(f[39])=="0A140880C0011001180120CD89012800300238014800");
  f[61]=new byte[0];c.Scan().Wait();HallTests.Put(c,new[]{"W","A","S","D"},t=>{t.Down=150;t.Up=300;return t;});HallTests.Put(c,new[]{"Esc"},t=>{t.Rapid=false;return t;});
  Ok("Wooting: split sensitivity and one key off",Out(s).Last(x=>x.Substring(6,4)=="1D01")=="01D1DA1D011A000A12"+"0842086108620863"+"120808E6840110CD8901"+"0A0408201800"&&!HallTests.At(c,"Esc").Rapid&&HallTests.At(c,"W").Down==150&&HallTests.At(c,"W").Up==300&&!c.Bad);
  c.MarkAll(c.MagBase.Ids);c.EditTune(t=>{t.Rapid=false;return t;});c.ApplySwitches().Wait();Ok("Wooting: everything off",f[61].Length==0&&c.MagBase.Tunes.All(t=>!t.Rapid)&&f[39].Skip(8).Take(2).SequenceEqual(new byte[]{0x18,0})&&!c.Bad&&!c.MagDirty);
  HallTests.Put(c,new[]{"W"},t=>{t.Rapid=true;t.Down=t.Up=500;return t;});
  Ok("Wooting: one key on lists the others as off",HallTests.At(c,"W").Rapid&&HallTests.At(c,"W").Down==500&&c.MagBase.Tunes.Count(t=>t.Rapid)==1&&f[39][9]==1&&f[61].Length>60&&!c.Bad&&!c.MagDirty&&s.Bad==0);
  c.MarkAll(c.MagBase.Ids);c.EditTune(t=>{t.Rapid=true;t.Down=200;t.Up=400;return t;});c.ApplySwitches().Wait();Ok("Wooting: everything on needs no groups",f[61].Length==0&&c.MagBase.Tunes.All(t=>t.Rapid&&t.Down==200&&t.Up==400)&&!c.Bad);
  // many different values
  c.MarkAll(c.MagBase.Ids.Take(55));c.EditTune(t=>{t.Act=600;return t;});c.ApplySwitches().Wait();Ok("Wooting: long list moves the common value",c.MagBase.Tunes.Count(t=>t.Act==600)==55&&c.MagBase.Tunes.Count(t=>t.Act==2000)==6&&!c.Bad);
  // failures
  var was=new[]{39,61,49}.Select(a=>Hx(f[a])).ToArray();foreach(int area in new[]{0x11,0x15,0x1D}){s.Deaf=area;c.MarkAll(c.MagBase.Ids.Take(20));c.EditTune(t=>{t.Act=900;t.Down=700;return t;});if(area==0x11)c.MarkAll(c.MagBase.Ids);c.EditTune(t=>{t.Act=900;t.Down=700;return t;});c.ApplySwitches().Wait();
   Ok("Wooting: ignored write "+area.ToString("X2")+" is noticed and undone",c.Bad&&c.MagBase.Tunes.Count(t=>t.Act==600)==55&&c.MagBase.Tunes.All(t=>t.Down==200)&&new Func<bool>(()=>{c.Scan().Wait();return c.MagBase.Tunes.Count(t=>t.Act==600)==55;})());c.ResetSwitches();}
  Ok("Wooting: old profile bytes are back",Hx(f[39])==was[0]&&Hx(s.Ram[39])==was[0]&&Hx(f[49])==was[2]);
  // SOCD
  s.Log.Clear();HallTests.Pair(c,"A","D",0);o=Out(s);Ok("Wooting: SOCD message matches the capture",o.Count==1&&o[0]=="01D1DA180012000A0C2A06086310041800406148001000"+"1801"&&s.Log.Contains("F35")&&Hx(f[52])==o[0].Substring(14)&&c.MagBase.Pairs.Count==1&&!c.Bad);
  f[52]=H("0A0C2A060863100418004061480 00A091A02087740AB014800 10001802".Replace(" ",""));c.Scan().Wait();Ok("Wooting: other special keys are not shown as pairs",c.MagBase.Pairs.Count==1&&c.Mag.MaxPairs==9);
  HallTests.Pair(c,"W","S",2);Ok("Wooting: second pair, toggle key kept",f[52].Skip(14).Take(11).SequenceEqual(H("0A091A02087740AB014800"))&&c.MagBase.Pairs.Count==2&&!c.Bad);
  s.Log.Clear();HallTests.Pair(c,"Menu","Q",0);Ok("Wooting: key with another job refused",c.Bad&&Quiet(s)&&c.MagBase.Pairs.Count==2);c.ResetSwitches();
  var sp=Hx(f[52]);s.Refuse=53;HallTests.Pair(c,"E","R",0);Ok("Wooting: refused save reported",c.Bad&&Hx(f[52])==sp);s.Refuse=-1;c.ResetSwitches();
  foreach(var x in c.MagDraft.Pairs.ToList())c.DropPair(x);c.ApplySwitches().Wait();Ok("Wooting: pairs removed, toggle key stays",Hx(f[52])=="0A091A02087740AB01480010001801"&&!c.Bad);
  // light
  var rows=Hx(f[35]);HallTests.Light(c,l=>{l.Bright=100;return l;});Ok("Wooting: brightness stored, colours and effect kept",Hx(f[50])=="0A12086410FFFF0318FFFF0320FFFF0328FFFF0322080A064A04087F1000"&&Hx(f[35])==rows&&!c.LightDirty&&!c.Bad);
  s.Deaf=0x16;var core=Hx(f[50]);s.Refuse=8;HallTests.Light(c,l=>{l.Bright=10;return l;});Ok("Wooting: failed light change reported",c.Bad&&Hx(f[50])==core);s.Refuse=s.Deaf=-1;
  Ok("Wooting: every frame well formed, nothing forbidden",s.Bad==0);
  // another slot
  s=new SimWootingKeys(0x1322){Firmware=new byte[]{2,13,0},Slot=2};c=HallTests.Make(s);Ok("Wooting: 60HE+ 2.13 is a checked one",c.Def.Name=="Wooting 60HE+"&&c.Trusted);HallTests.Put(c,new[]{"Q"},t=>{t.Act=1000;return t;});Ok("Wooting: slot 2 written, others not",Out(s).Last().Substring(6,4)=="1505"&&s.Flash[2][49].Length>0&&s.Flash[0][49].Length==0&&!c.Bad);
  // unchecked models and versions ask first
  foreach(var x in new[]{new SimWootingKeys(0x1342),new SimWootingKeys(0x1322),new SimWootingKeys(0x1401)}){c=HallTests.Make(x);c.MarkAll(c.MagBase.Ids.Take(1));c.EditTune(t=>{t.Act=1000;return t;});c.ApplySwitches().Wait();bool none=Quiet(x)&&!c.Trusted;HallTests.Put(c,new[]{"Q"},t=>{t.Act=1000;return t;});Ok("Wooting: "+c.Def.Name+" asks first",none&&!c.Bad&&HallTests.At(c,"Q").Act==1000&&x.Bad==0);}
  Ok("Wooting: 80HE drawn from its keymap, one space key",c.Def.Keys.Count==87&&c.Def.Keys.Count(k=>k.Label=="Space")==1&&HallTests.Key(c,"F12")==13&&HallTests.Key(c,"Up")==0x8F);
  c=HallTests.Make(new SimWootingKeys(0x1340){Shape=1});Ok("Wooting: ISO",c.Def.Keys.Count==62&&c.Def.Units==15&&c.Def.Height==5&&HallTests.Key(c,"#")==0x6C&&HallTests.Key(c,"\\")==0x81);
  c=HallTests.Make(new SimWootingKeys(0x1340){Shape=3});Ok("Wooting: split space bar",c.Def.Keys.Count==63&&c.Def.Units==15&&c.Def.Keys.Count(k=>k.Label=="Space")==2);
  c=HallTests.Make(new SimWootingKeys(0x1340){Shape=4});Ok("Wooting: split space bar ISO",c.Def.Keys.Count==64&&c.Def.Height==5);
  // shown only
  foreach(var x in new[]{new SimWootingKeys(0x1230),new SimWootingKeys{Family=1},new SimWootingKeys{Firmware=new byte[]{3,0,0}},new SimWootingKeys{Firmware=new byte[]{2,14,0,45,98}}}){c=HallTests.Make(x);c.Trust().Wait();c.MarkAll(c.MagBase.Ids);c.EditTune(t=>{t.Act=900;return t;});c.ApplySwitches().Wait();Ok("Wooting: view only "+x.Device.Product.ToString("X4")+" "+x.Family+" "+x.Firmware.Length+"."+x.Firmware[0],c.Board.View&&c.Board.Url=="https://wootility.io/"&&c.MagBase.Tunes.Length>60&&Quiet(x));}
  // the maker's page
  foreach(var x in new[]{new SimWootingKeys{Firmware=new byte[]{2,12,1}},new SimWootingKeys(0x1300){Page=0x1337},new SimWootingKeys(0x1101){Page=0x1337},new SimWootingKeys(0x1510),new SimWootingKeys{Shape=2}}){c=HallTests.Make(x);Ok("Wooting: official page for "+x.Device.Product.ToString("X4"),c.Kb==null&&c.Items.Count==1&&c.Items[0].Url=="https://wootility.io/"&&c.Items[0].Name.StartsWith("Wooting ")&&Quiet(x)&&(x.Page==0xFF55||x.Log.Count==0));}
  s=new SimWootingKeys{Refuse=1};c=HallTests.Make(s);Ok("Wooting: no identity, no writes",c.Kb==null&&Quiet(s)&&s.Log.Count==1);
  Ok("Wooting: update mode and other makers are left alone",!Owned(D(0x131F,0xFF55))&&!Owned(D(0x1312,0xFF53))&&!Owned(D(0x1312,0xFFFF)));
 }
 static bool Owned(Device d){return WootingHalls.List[0].Owns(d);}
}
