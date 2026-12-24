using System;using System.Linq;using Hayen;
static class UpdateTests{
 public static void Run(Action<string,bool> Ok,string dir){
  var now=new Version(0,23,0);Func<string,Version> look=t=>Update.Parse("{\"tag_name\":\""+t+"\",\"assets\":[]}",now);Func<string,bool> bad=t=>{try{Update.Parse(t,now);return false;}catch{return true;}};
  Ok("update: newer release found",look("v1.2")==new Version(1,2,0)&&look("0.23.1")==new Version(0,23,1));Ok("update: 0.100 is newer than 0.23",look("v0.100")!=null);
  Ok("update: same or older is no update",new[]{"v0.23","0.23.0","v0.22.1","v0.9"}.All(t=>look(t)==null));Ok("update: unreadable answers reported",bad("{}")&&bad("[]")&&bad("{\"tag_name\":\"new\"}"));
  Ok("update: version names",Update.Name(now)=="0.23"&&Update.Name(new Version(0,23,1))=="0.23.1");
 }}
