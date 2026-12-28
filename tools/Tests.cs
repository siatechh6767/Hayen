// Checks the ported protocol against byte layouts read from v0.3, using simulated devices only.
using System;using System.IO;using System.Linq;using System.Threading;using System.Threading.Tasks;using Hayen;
static class Tests{
 static int bad,n;static void Ok(string s,bool v){n++;if(!v)bad++;Console.WriteLine((v?"ok    ":"FAIL  ")+s);}
 static bool Throws(Action a){try{a();return false;}catch{return true;}}
 static int Main(){MouseSession.Pace=0;string dir=Path.Combine(Path.GetTempPath(),"Hayen-test-"+Guid.NewGuid().ToString("N"));
  var b=new SimBus();var ms=b.List().First(x=>x.IsMouse);var kb=b.List()[0];
  using(var s=new MouseSession(b,ms)){s.Prepare();
   Ok("receiver probe order A7,13,10,1C",b.Log.Select(x=>x.Substring(8,2)).SequenceEqual(new[]{"A7","13","10","1C"}));
   Ok("command frame",b.Log[3]=="FEAT 06-1C-00-00-01-00-00-01-00-00-00-00-00-00-00-00");
   var v=s.Values();Ok("values",v.DPI==1600&&v.Polling==1000&&v.LOD==1&&v.Motion&&!v.Hyper);
   b.Log.Clear();var w=v;w.DPI=3200;w.Polling=8000;w.LOD=2;w.Motion=false;w.Hyper=true;s.Apply(w,v);
   Ok("input hold frame",b.Log[0].StartsWith("FEAT 03-1B-1A-00-00-01-00"));
   Ok("dpi frame 3200 -> 63",b.Log[1]=="FEAT 06-03-00-00-01-00-03-01-00-3F-00-00-00-00-00-00");
   Ok("input resume frame",b.Log[2].StartsWith("FEAT 03-1C-1B-00-00-01-00"));
   Ok("polling 8000 -> 4",b.Log[4]=="FEAT 06-05-00-00-01-00-01-01-04-00-00-00-00-00-00-00");
   Ok("write/read pairs",string.Join(",",b.Log.Skip(4).Select(x=>x.Substring(8,2)))=="05,06,07,08,0D,0E,16,17");
   Ok("round trip",s.Values().Same(w));b.Log.Clear();s.Apply(w,w);Ok("nothing changed -> nothing written",b.Log.Count==0);
   var q=w;q.DPI=3210;Ok("dpi off the 50 grid refused",Throws(()=>s.Apply(q,w))&&b.Log.Count==0);}
  Ok("commands and pause use separate interfaces",ms.Feature==16&&ms.Pause!=null&&ms.Pause.Page==0xFF00&&b.List().Count(x=>x.IsMouse)==1);
  Ok("mouse protocol refuses a keyboard",Throws(()=>new MouseSession(b,kb)));Ok("VIA refuses a mouse",Throws(()=>Via.Version(b,ms)));
  Ok("via version/layers",Via.Version(b,kb)==12&&Via.Layers(b,kb)==4);Ok("get Esc",Via.Get(b,kb,0,0,0)==41);
  b.Log.Clear();Via.Set(b,kb,0,2,0,224);Ok("set frame",b.Log.Any(x=>x.StartsWith("OUT 00-05-00-02-00-00-E0")));Ok("set verified",Via.Get(b,kb,0,2,0)==224);
  Ok("bulk map equals memory",Via.ReadMap(b,kb,5,14,4).SequenceEqual(b.Map));
  // app flows
  SynchronizationContext.SetSynchronizationContext(null);b=new SimBus();var c=new Core(b,dir);bool say=true;int asked=0;c.Ask=(h,t,o)=>{asked++;return Task.FromResult(say);};
  c.Scan().Wait();Ok("scan connects both",c.Kb!=null&&c.Ms!=null&&c.Layers==4);
  var caps=c.Def.Keys.First(k=>k.Label=="Caps");c.Pick(caps);c.WriteKey().Wait();Ok("no write before a read",asked==0);
  c.ReadKey().Wait();Ok("read Caps",c.Current==57);c.SetTarget(224);say=false;c.WriteKey().Wait();Ok("cancel writes nothing",Via.Get(b,c.Kb,0,2,0)==57);
  say=true;c.WriteKey().Wait();Ok("write Caps -> LCtrl",Via.Get(b,c.Kb,0,2,0)==224&&c.CanUndo);Ok("backup file",File.ReadAllText(Path.Combine(dir,"last-key-backup.txt"))=="layer=0 row=2 col=0 old=57 new=224");
  c.UndoKey().Wait();Ok("undo",Via.Get(b,c.Kb,0,2,0)==57&&!c.CanUndo);
  c.Pick(c.Def.Keys.First(k=>k.Label=="Fn"));c.ReadKey().Wait();asked=0;c.WriteKey().Wait();Ok("advanced key locked",c.Current==0x5101&&asked==0);
  c.SaveKeyboard().Wait();Via.Set(b,c.Kb,0,1,1,5);c.RestoreKeyboard().Wait();Ok("keyboard profile restore",Via.Get(b,c.Kb,0,1,1)==20);
  c.Edit(new MouseProfile{DPI=800,Polling=4000,LOD=0,Motion=false,Hyper=true});Ok("draft is dirty",c.Dirty);c.ApplyMouse().Wait();Ok("mouse apply",b.Dpi==800&&b.Hz==3&&b.Lod==0&&!c.Dirty);
  c.SaveMouse();var d=c.Draft;d.DPI=400;c.Edit(d);b.Dpi=1200;c.ApplyMouse().Wait();Ok("changed elsewhere -> refuse",b.Dpi==1200&&c.Bad);
  c.ReadMouse().Wait();c.LoadMouse();Ok("mouse profile load",c.Draft.DPI==800&&c.Dirty);
  File.WriteAllText(Path.Combine(dir,"ten-air-native.json"),"{\n  \"DPI\": 1600,\n  \"Polling\": 2000,\n  \"LOD\": 1,\n  \"Motion\": true,\n  \"Hyper\": false\n}");c.LoadMouse();Ok("v0.3 profile file loads",c.Draft.DPI==1600&&c.Draft.Polling==2000);
  b.Mouse=false;c.Poll().Wait();Ok("unplug noticed",c.Ms==null);b.Mouse=true;c.Poll().Wait();Ok("replug noticed",c.Ms!=null);
  var v2=Definition.Load(Res.Text("qk61v2.json"),true);Ok("61 keys in both layouts",c.Def.Keys.Count==61&&v2.Keys.Count==61);
  // other VIA keyboards. Fixtures are made up; the fetcher is a stub, so no network is used.
  string kle="{\"name\":\"Kle\",\"vendorId\":\"0xABCD\",\"productId\":\"0x0001\",\"matrix\":{\"rows\":3,\"cols\":3},\"layouts\":{\"labels\":[\"Split\",[\"Bottom\",\"A\",\"B\",\"C\"]],\"keymap\":[[\"0,0\",{\"x\":0.5,\"w\":2},\"0,1\\n\\n\\n0,0\",{\"x\":3},\"0,1\\n\\n\\n0,1\",\"0,2\\n\\n\\n0,1\"],[{\"y\":0.25,\"h\":2},\"1,0\"],[{\"r\":90,\"rx\":3,\"ry\":1},\"2,2\"]]}}";
  var kd=Definition.Load(kle);Ok("KLE offsets, height, rotation",kd.Keys.Count==4&&kd.Keys[1].X==1.5&&kd.Keys[1].W==2&&kd.Keys[2].Y==1.25&&kd.Keys[2].H==2&&kd.Keys[3].R==90&&Math.Abs(kd.Units-3.5)<1e-9&&Math.Abs(kd.Height-3.25)<1e-9);
  kd.Arrange(4);Ok("layout option: first option in high bits",kd.Keys.Count==5&&kd.Keys[1].X==1.5&&kd.Keys[2].X==2.5&&kd.Keys[2].Col==2);kd.Arrange(2);Ok("second option leaves the first alone",kd.Keys.Count==4);
  Ok("bad files refused",new[]{"{}","[]","{\"name\":1}",kle.Replace("\"2,2\"","\"9,9\""),kle.Replace("0xABCD","zz")}.All(t=>Throws(()=>Definition.Load(t))));
  string comp="{\"name\":\"Comp\",\"vendorProductId\":4294836229,\"matrix\":{\"rows\":2,\"cols\":2},\"layouts\":{\"width\":2,\"height\":2,\"labels\":[\"Split\"],\"optionKeys\":{\"0\":{\"0\":[{\"row\":1,\"col\":0,\"x\":0,\"y\":1,\"w\":2,\"h\":1},{\"row\":-1,\"col\":-1,\"x\":0,\"y\":1,\"d\":true}],\"1\":[{\"row\":1,\"col\":0,\"x\":0,\"y\":1},{\"row\":1,\"col\":1,\"x\":1,\"y\":1}]}},\"keys\":[{\"row\":0,\"col\":0,\"x\":0,\"y\":0},{\"row\":0,\"col\":1,\"x\":1,\"y\":0}]}}";
  int calls=0;Func<string,string> net=u=>{calls++;if(u.EndsWith("supported_kbs.json"))return "{\"vendorProductIds\":{\"v2\":[1],\"v3\":[4294836229]}}";if(u.EndsWith("/v3/4294836229.json"))return comp;throw new Exception("404");};
  b=new SimBus{LayoutBits=1};b.Become("Comp",0xFFFE,0x0005,2,2);c=new Core(b,dir);c.Ask=(h,t,o)=>{asked++;return Task.FromResult(say);};c.Catalog.Online=()=>false;c.Catalog.Fetch=net;
  c.Scan().Wait();Ok("offline: unknown keyboard gets no commands and no request",c.Kb==null&&calls==0&&!b.Log.Any(x=>x.StartsWith("OUT")));
  c.Catalog.Online=()=>true;c.Scan().Wait();Ok("online: definition found, 32-bit id",c.Kb!=null&&c.Def.Name=="Comp"&&calls==2);Ok("stored layout option applied",c.Def.Keys.Count==4);Ok("labels come from the keyboard",c.LabelOf(c.Def.Keys[1])=="B");
  c.Pick(c.Def.Keys[0]);c.ReadKey().Wait();c.SetTarget(40);asked=0;c.WriteKey().Wait();c.RestoreKeyboard().Wait();Ok("unchecked keyboard is view only",asked==0&&!b.Log.Any(x=>x.StartsWith("OUT 00-05"))&&!c.Trusted);
  say=false;c.Trust().Wait();Ok("declining keeps it view only",!c.Trusted);say=true;c.Trust().Wait();c.WriteKey().Wait();Ok("allowed, then written and relabelled",c.Trusted&&Via.Get(b,c.Kb,0,0,0)==40&&c.LabelOf(c.Def.Keys[0])=="Enter");
  int before=calls;var c2=new Core(b,dir);c2.Catalog.Fetch=net;c2.Scan().Wait();Ok("cache and permission survive a restart",c2.Kb!=null&&c2.Trusted&&calls==before);
  string sites="";b=new SimBus{Mouse=false};b.Become("Keychron Q1 HE",0x3434,0x0B10,2,2);c=new Core(b,Path.Combine(dir,"kc"));c.Catalog.Fetch=u=>{sites+=u+" ";if(u.EndsWith("supported_kbs.json"))return "{\"vendorProductIds\":{\"v2\":[1],\"v3\":[2]}}";if(u=="https://launcher.keychron.com/static/device/875825936/json/v3.json")return comp.Replace("4294836229","875825936");throw new Exception("404");};
  c.Scan().Wait();Ok("Keychron board missing from VIA: layout from Keychron itself, link kept",c.Kb!=null&&c.Def.Keys.Count>0&&c.Board.Url.Contains("keychron"));b.Become("Other",0x9999,0x0B10,2,2);sites="";c.Scan().Wait();Ok("other makers are never looked up at Keychron",!sites.Contains("keychron"));
  File.WriteAllText(Path.Combine(dir,"k.json"),kle);b.Become("Kle",0xABCD,1,3,3);c.AddKeyboard(Path.Combine(dir,"k.json")).Wait();Ok("keyboard added from file",c.Kb!=null&&c.Def.Name=="Kle"&&!c.Trusted);File.WriteAllText(Path.Combine(dir,"x.json"),"{}");c.AddKeyboard(Path.Combine(dir,"x.json")).Wait();Ok("wrong file explained",c.Bad);
  b=new SimBus{Keyboard=false,Mouse=false};b.Extra.Add(new Device{Path="v",Name="VENOM60HE",Vendor=1,Product=2,Page=0xFF60,Usage=0x61,Input=33,Output=33});b.Extra.Add(new Device{Path="a",Name="ATK F1",Vendor=0x373B,Product=0x11E4,Page=0xFF04,Usage=2,Feature=20});b.Extra.Add(new Device{Path="e",Name="ATK Hex80",Vendor=0x373B,Product=0x10FF,Page=0xFF60,Usage=0x61,Input=33,Output=33});
  c=new Core(b,dir);c.Catalog.Fetch=net;c.Scan().Wait();Ok("Venom and ATK recognised, nothing sent",c.Kb==null&&c.Ms==null&&c.Items.Count==3&&c.Items[0].Name=="Geonworks VENOM60HE"&&c.Items[0].Keyboard&&c.Items[1].Name=="ATK F1"&&!c.Items[1].Keyboard&&c.Items.All(x=>!x.Ready&&x.Url!=null)&&b.Log.Count==0);
  Func<string,int,int,int[],Item> guest=(nm,v,p,us)=>Item.Other(us.Select(u=>new Device{Name=nm,Vendor=v,Product=p,Page=u<0?0x0C:1,Usage=Math.Abs(u)}));
  var rz=guest("Razer Viper V3 Pro",0x1532,1,new[]{6,2});var lg=guest("USB Receiver",0x046D,2,new[]{6,2,-1});Ok("Razer and Logitech mice",rz!=null&&!rz.Keyboard&&rz.Name=="Razer Viper V3 Pro"&&lg!=null&&!lg.Keyboard&&lg.Name=="Logitech");
  Ok("keyboards told apart",guest("Wooting 60HE",0x31E3,3,new[]{6,2}).Keyboard&&guest("Razer Huntsman V3",0x1532,4,new[]{6,2}).Keyboard);Ok("a headset is not a mouse",guest("Logitech PRO X Headset",0x046D,5,new[]{-1})==null);var gm=guest("Generic Mouse",0x1234,6,new[]{2});Ok("unknown brand is still listed",gm!=null&&gm.Name=="Generic Mouse"&&gm.Url==null&&!gm.Ready);Ok("laptop and virtual devices are not",!new Device{Path=@"\\?\hid#converteddevice&col01#5"}.External&&!new Device{Path=@"\\?\hid#vid_046d&pid_c231#2",Vendor=0x046D,Product=0xC231}.External&&new Device{Path=@"\\?\hid#vid_046d&pid_c53f&mi_02",Vendor=0x046D,Product=0xC53F}.External);
  Ok("every brand link is https",Brand.All.Count>=25&&Brand.All.All(x=>x.Url.StartsWith("https://")));
  // Attack Shark X3. Expected bytes: capture published by a second, independent project.
  var xs=new SharkState{Stages=new[]{800,1600,2400,3200,5000,26000},LOD=0};var f4=Shark.Sensor(xs);
  Ok("X3 sensor frame matches a real capture",BitConverter.ToString(f4,0,52)=="04-38-01-00-00-3F-00-00-0F-1F-2F-3F-63-07-00-00-00-00-00-00-00-02-00-00-01-FF-00-00-00-FF-00-00-00-FF-FF-FF-00-00-FF-FF-FF-00-FF-FF-40-00-FF-FF-FF-01-0E-"+((f4.Take(50).Sum(x=>(int)x)-0x3D)&255).ToString("X2"));
  Ok("X3 polling frames",BitConverter.ToString(Shark.Rate(1000))=="06-09-01-01-FE-00-00-00-00"&&Shark.Rate(125)[3]==8&&Throws(()=>Shark.Rate(8000)));
  var y=xs.With(new MouseProfile{DPI=2400,Polling=500,LOD=1});Ok("known DPI selects its stage",y.Active==2&&y.Stages[2]==2400);y=y.With(new MouseProfile{DPI=2450,Polling=500,LOD=1});Ok("new DPI replaces the active stage only",y.Active==2&&y.Stages[2]==2450&&y.Stages[1]==1600);
  b=new SimBus{Mouse=false,SharkOn=true};c=new Core(b,dir);string asks="";c.Ask=(h,t,o)=>{asks+=t;return Task.FromResult(say);};c.Scan().Wait();Ok("X3 found, nothing sent on connect",c.IsShark&&!c.SharkKnown&&c.Dirty&&!b.Log.Any(x=>x.StartsWith("FEAT")));
  say=false;c.ApplyMouse().Wait();Ok("X3 cancel sends nothing, warning shown",!b.Log.Any(x=>x.StartsWith("FEAT"))&&asks.Contains("복구할 수 없습니다"));say=true;c.ApplyMouse().Wait();Ok("X3 first apply sends sensor and polling only",string.Join(",",b.Log.Where(x=>x.StartsWith("FEAT")).Select(x=>x.Substring(5,2)))=="04,06"&&!c.Dirty);
  b.Log.Clear();var xd=c.Draft;xd.Polling=500;c.Edit(xd);c.ApplyMouse().Wait();Ok("X3 sends only what changed",b.Log.Count(x=>x.StartsWith("FEAT"))==1&&b.Log.Any(x=>x.StartsWith("FEAT 06-09-01-02-FD")));
  c=new Core(b,dir);c.Scan().Wait();Ok("X3 last sent values remembered",c.SharkKnown&&c.Draft.Polling==500&&!c.Dirty);b.Mouse=true;c.Scan().Wait();Ok("second mouse does not steal the page",c.Items.Count(x=>!x.Keyboard)==2&&c.IsShark);c.Use(c.Items.First(x=>x.Name.Contains("Ten Air"))).Wait();Ok("open Ten Air",!c.IsShark&&c.Info.Kind.StartsWith("ten"));c.Scan().Wait();Ok("choice survives a scan",c.Info.Kind.StartsWith("ten"));c.Use(c.Items.First(x=>x.Dev.IsShark)).Wait();Ok("and back",c.IsShark);
  Ok("Ten Air protocol refuses the X3",Throws(()=>new MouseSession(b,b.List().First(x=>x.IsShark)))&&Throws(()=>Shark.Send(b,b.List().First(x=>x.IsMouse),xs,null)));
  // Logitech HID++
  Ok("DPI range list",LogiSession.Values(new byte[]{0,100,0xE0,50,0x01,0x2C,0,0}).SequenceEqual(new[]{100,150,200,250,300})&&LogiSession.Values(new byte[]{1,0x90,3,0x20,0,0}).SequenceEqual(new[]{400,800})&&LogiSession.Values(new byte[]{0xE0,50,1,0}).Length==0);
  foreach(var ext in new[]{true,false}){string g=ext?"extended: ":"classic: ";var lg0=new SimLogi.State{Extended=ext};b=new SimBus{Mouse=false,Logi=lg0};c=new Core(b,dir);c.Ask=(h,t,o)=>{asks=t;return Task.FromResult(say);};c.Scan().Wait();
   Ok(g+"found behind receiver, described by itself",c.IsLogi&&c.Info.Name=="Logitech PRO X SUPERLIGHT 2"&&c.Info.Max==(ext?32000:25600)&&c.Info.Rates.SequenceEqual(ext?new[]{125,250,500,1000,2000,4000,8000}:new[]{125,250,500,1000})&&(c.Info.Lods!=null)==ext);Ok(g+"reads values",c.Base.DPI==800&&c.Base.Polling==1000);
   Ok(g+"connecting changes nothing",lg0.Mode==1&&!lg0.Log.Any(x=>x.StartsWith("01-05-1")));
   var e1=c.Draft;e1.DPI=1610;e1.Polling=500;if(ext)e1.LOD=2;c.Edit(e1);Ok(g+"DPI snaps to a supported value",c.Draft.DPI==1600);say=false;c.ApplyMouse().Wait();Ok(g+"cancel keeps onboard mode",lg0.Mode==1&&lg0.Dpi==800);say=true;c.ApplyMouse().Wait();
   Ok(g+"applied in host mode and read back",lg0.Mode==2&&lg0.Dpi==1600&&lg0.Rate==500&&(!ext||lg0.Lod==2)&&!c.Dirty&&!c.Bad);Ok(g+"onboard memory never written",!lg0.Log.Any(x=>x.StartsWith("01-05-5")||x.StartsWith("01-05-6")||x.StartsWith("01-05-7")||x.StartsWith("01-05-8")));
   c.SaveMouse();c.UseOnboard().Wait();Ok(g+"back to onboard profile",lg0.Mode==1&&c.Base.DPI==800&&c.Base.Polling==1000);c.LoadMouse();Ok(g+"profile loads",c.Draft.DPI==1600&&c.Dirty);
   lg0.On=false;for(int i=0;i<4;i++)c.Poll().Wait();Ok(g+"sleeping mouse noticed",c.Ms==null);lg0.On=true;for(int i=0;i<4;i++)c.Poll().Wait();Ok(g+"and found again",c.IsLogi);}
  // plugging and unplugging
  b=new SimBus{Keyboard=false,Mouse=false};c=new Core(b,dir);c.Scan().Wait();Ok("nothing connected, nothing listed",c.Items.Count==0);
  b.Mouse=true;c.Poll().Wait();Ok("plug in: listed on the next tick",c.Items.Count==1&&c.Items[0].Ready&&((string)c.Status).Contains("연결됨"));
  b.Logi=new SimLogi.State{On=false};c.Poll().Wait();Ok("second mouse listed beside the first, asks to be switched on",c.Items.Count==2&&c.Items[1].Asleep&&((string)c.Items[1].Status).Contains("전원")&&c.Info.Kind.StartsWith("ten"));{var napBus=new SimBus{Mouse=false,Keyboard=false,Logi=new SimLogi.State()};var nap=new Core(napBus,dir);nap.Scan().Wait();string hadName=nap.Items[0].Name;napBus.Logi.On=false;nap.Scan().Wait();Ok("a mouse that falls asleep keeps its name",nap.Items[0].Asleep&&nap.Items[0].Name==hadName);var left=nap.Items[0].Left();Ok("what stays of an unplugged one offers nothing",left.Gone&&!left.Ready&&left.Url==null&&left.Name==hadName&&!nap.Items[0].Gone);}
  b.Logi.On=true;c.Poll().Wait();Ok("wakes up: ready one tick later",c.Items[1].Ready&&c.Items[1].Name.Contains("SUPERLIGHT"));
  b.Extra.Add(new Device{Path="nn",Name="NoName Mouse",Vendor=0x9999,Product=1,Page=1,Usage=2});c.Poll().Wait();Ok("unknown brand listed too",c.Items.Count==3&&c.Items[2].Name=="NoName Mouse");
  c.Use(c.Items[1]).Wait();var ld=c.Draft;ld.DPI=1200;c.Edit(ld);b.Keyboard=true;c.Poll().Wait();Ok("plugging another device keeps unsaved edits",c.IsLogi&&c.Draft.DPI==1200&&c.Dirty&&c.Items.Count==4);
  b.Logi=null;c.Poll().Wait();Ok("unplug: card gone, page falls back",c.Items.Count==3&&!c.IsLogi&&c.Ms!=null&&((string)c.Status).Contains("해제"));
  Ok("normal start without --demo",Demo.Simulated(null)!=null);Ok("demo start",Demo.Simulated("--demo")!=null&&Demo.Simulated("--demo=SimPulsar").Fake!=null);Ok("demo Superstrike has analog buttons",Demo.Simulated("--demo=strike").Logi.Hits);
  BoardTests.Run(Ok,dir);AtkTests.Run(Ok,dir);MakerTests.Run(Ok,dir);HallTests.Run(Ok,dir);UpdateTests.Run(Ok,dir);PowerTests.Run(Ok,dir);ExtraTests.Run(Ok,dir);LogiExtraTests.Run(Ok,dir);AutoStartTests.Run(Ok,dir);ShapeTests.Run(Ok,dir);
  // Read-only: enumerating must match v0.3's diagnostics page. No device is opened for writing.
  var real=new HidBus().List();Console.WriteLine("real HID interfaces: "+real.Count+", supported: "+real.Count(x=>x.IsMouse||x.IsKeyboard));Ok("enumerate real HID",real.Count>0);
  // every Korean literal in the source needs an English entry with the same placeholders
  var src=Directory.GetFiles("src","*.cs",SearchOption.AllDirectories).Where(f=>!f.EndsWith("Lang.cs")).SelectMany(f=>System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f),"\"((?:[^\"\\\\]|\\\\.)*[\uAC00-\uD7A3](?:[^\"\\\\]|\\\\.)*)\"").Cast<System.Text.RegularExpressions.Match>().Select(m=>m.Groups[1].Value)).SelectMany(s=>s.Contains("|")?s.Split('|').Select(x=>System.Text.RegularExpressions.Regex.Replace(x,"^\\d+:","")).Where(x=>x.Any(ch=>ch>=0xAC00&&ch<=0xD7A3)):new[]{s}).Distinct().ToList();
  // Tests.exe --list writes the strings translators need
  if(Environment.GetCommandLineArgs().Contains("--list"))File.WriteAllLines("build/strings.txt",src.Where(L.En.ContainsKey).Select((s,i)=>(i+1)+"\t"+s+"\t"+L.En[s]));
  foreach(var id in L.Ids.Skip(2)){var t=L.Table(id);var gaps=src.Where(s=>L.En.ContainsKey(s)&&(!t.ContainsKey(s)||t[s].Trim()==""||string.Join("",System.Text.RegularExpressions.Regex.Matches(t[s],"\\{[^}]*\\}").Cast<System.Text.RegularExpressions.Match>().Select(m=>m.Value).OrderBy(x=>x))!=string.Join("",System.Text.RegularExpressions.Regex.Matches(s,"\\{[^}]*\\}").Cast<System.Text.RegularExpressions.Match>().Select(m=>m.Value).OrderBy(x=>x)))).ToList();foreach(var s in gaps.Take(5))Console.WriteLine("   "+id+": "+s);Ok(id+": every string translated, placeholders kept ("+gaps.Count+" missing)",gaps.Count==0);}
  var miss=src.Where(s=>s!="한국어"&&!s.EndsWith("(0x{0:x2})")&&!L.En.ContainsKey(s)).ToList();foreach(var s in miss)Console.WriteLine("   untranslated: "+s);Ok(src.Count+" strings all have English",miss.Count==0&&src.Count>100);
  Func<string,string> holes=s=>string.Join(",",System.Text.RegularExpressions.Regex.Matches(s,@"\{\d[^}]*\}").Cast<System.Text.RegularExpressions.Match>().Select(m=>m.Value).OrderBy(x=>x));Ok("placeholders match",L.En.All(p=>holes(p.Key)==holes(p.Value)));
  Msg sm=L.M("검색 완료 · 키보드 {0} / 마우스 {1}","연결됨","미연결");string ko=sm;L.Now="en";Ok("message follows the language",ko=="검색 완료 · 키보드 연결됨 / 마우스 미연결"&&(string)sm=="Scan done · keyboard connected / mouse not connected");L.Now="ko";
  string was=Path.Combine(dir,"was"),now=Path.Combine(dir,"now");Core.BringOver(was,now);Ok("no old data, nothing made",!Directory.Exists(now));
  Directory.CreateDirectory(Path.Combine(was,"keyboards"));File.WriteAllText(Path.Combine(was,"settings.json"),"a");File.WriteAllText(Path.Combine(was,"keyboards","k.json"),"b");Core.BringOver(was,now);
  Ok("old data copied, folders too",File.ReadAllText(Path.Combine(now,"settings.json"))=="a"&&File.ReadAllText(Path.Combine(now,"keyboards","k.json"))=="b"&&!Directory.Exists(now+".part"));Ok("old data kept",File.Exists(Path.Combine(was,"settings.json")));
  File.WriteAllText(Path.Combine(now,"settings.json"),"new");Core.BringOver(was,now);Ok("copied only once",File.ReadAllText(Path.Combine(now,"settings.json"))=="new");
  Directory.Delete(dir,true);Console.WriteLine((n-bad)+"/"+n+" passed");return bad;}
}
