using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Drawing;

namespace MusicArchive {
public static class NetData {
 public static Dictionary<string,object> Dict(object x){return x as Dictionary<string,object>??new Dictionary<string,object>();}
 public static string S(Dictionary<string,object> d,string k){object o;return d.TryGetValue(k,out o)?Convert.ToString(o):"";}
 public static object Get(Dictionary<string,object> d,string k){object o;return d.TryGetValue(k,out o)?o:null;}
 public static IEnumerable<Dictionary<string,object>> Arr(object x){var a=x as System.Collections.IEnumerable;if(a==null||x is string)yield break;foreach(object item in a){var d=item as Dictionary<string,object>;if(d!=null)yield return d;}}
 public static IEnumerable<Dictionary<string,object>> Arr(Dictionary<string,object> d,string k){return Arr(Get(d,k));}
 public static double Number(Dictionary<string,object> d,string k){double n;return Double.TryParse(S(d,k),out n)?n:0;}
 public static Dictionary<string,object> Parse(string s){return Dict(new JavaScriptSerializer{MaxJsonLength=32*1024*1024}.DeserializeObject(s));}
 public static string Encode(string s){return Uri.EscapeDataString(s??"");}
 public static string EscapeLucene(string s){return s.Replace("\\","\\\\").Replace("\"","\\\"");}
 public static WebClient Client(){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;var w=new TimeoutClient();w.Encoding=Encoding.UTF8;w.Headers[HttpRequestHeader.UserAgent]="MusicArchive/0.2.0 (https://github.com/nickdilla-rdp/music-archive)";return w;}
 class TimeoutClient:WebClient{protected override WebRequest GetWebRequest(Uri u){var r=base.GetWebRequest(u);r.Timeout=18000;var h=r as HttpWebRequest;if(h!=null)h.ReadWriteTimeout=18000;return r;}}
}
public static class Matching {
 public static string Status(string key,double seconds,IEnumerable<Wanted> list,bool known){if(!known)return "Не проверено";var m=list.Where(w=>w.Key==key).ToList();if(m.Count==0)return "Нет";if(seconds<=0||m.All(w=>w.Seconds<=0))return "Сверить";return m.Any(w=>w.Seconds>0&&Math.Abs(w.Seconds-seconds)<=3)?"Есть":"Версия?";}
 public static bool Exact(string a,string t,double duration,Wanted w){return Audio.Key(a,t)==w.Key&&duration>0&&w.Seconds>0&&Math.Abs(duration-w.Seconds)<=3;}
 public static double ParseSeconds(string s,bool ms){if(String.IsNullOrWhiteSpace(s))return 0;double n;var parts=s.Split(':');if(parts.Length==2&&Double.TryParse(parts[0],out n)){double sec;if(Double.TryParse(parts[1],out sec))return n*60+sec;}TimeSpan span;if(parts.Length==3&&TimeSpan.TryParse(s,out span))return span.TotalSeconds;if(Double.TryParse(s,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n)||Double.TryParse(s,out n))return Math.Max(0,ms?n/1000:n);return 0;}
}
public class FingerprintData {public double Seconds;public uint[] Values;}
public static class FingerprintService {
 public static string Executable{get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fingerprint","fpcalc.exe");}}
 public static FingerprintData Calculate(string p){
  if(!File.Exists(Executable))throw new IOException("Компонент акустических отпечатков не установлен.");
  var start=new ProcessStartInfo(Executable,"-raw -length 120 \""+p+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  using(var proc=Process.Start(start)){var output=proc.StandardOutput.ReadToEndAsync();var err=proc.StandardError.ReadToEndAsync();if(!proc.WaitForExit(90000)){try{proc.Kill();}catch{}throw new IOException("Тайм-аут аудиоанализа.");}string res=output.Result;var result=new FingerprintData();foreach(var line in res.Split('\n')){if(line.StartsWith("DURATION="))Double.TryParse(line.Substring(9).Trim(),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out result.Seconds);if(line.StartsWith("FINGERPRINT=")){var nums=new List<uint>();foreach(string x in line.Substring(12).Trim().Split(',')){uint u;int v;if(UInt32.TryParse(x,out u))nums.Add(u);else if(Int32.TryParse(x,out v))nums.Add(unchecked((uint)v));}result.Values=nums.ToArray();}}if(result.Values==null||result.Values.Length<20)throw new IOException("Не удалось построить акустический отпечаток.");return result;}
 }
 static int Pop(uint x){x=x-((x>>1)&0x55555555);x=(x&0x33333333)+((x>>2)&0x33333333);return (int)((((x+(x>>4))&0x0F0F0F0F)*0x01010101)>>24);}
 public static double Similarity(uint[] a,uint[] b){if(a==null||b==null||Math.Min(a.Length,b.Length)<20)return 0;double best=0;for(int shift=-6;shift<=6;shift++){int startA=Math.Max(shift,0),startB=Math.Max(-shift,0),n=Math.Min(a.Length-startA,b.Length-startB);if(n<20)continue;long diff=0;for(int i=0;i<n;i++)diff+=Pop(a[i+startA]^b[i+startB]);best=Math.Max(best,1.0-diff/(32.0*n));}return best;}
}
public static class Covers {
 public static byte[] Find(Track t,out string mime){mime="image/jpeg";if(t.Artist==""||t.Title==""||t.Seconds<=0)return null;
 using(var w=NetData.Client()){string q="artist:\""+NetData.EscapeLucene(t.Artist)+"\" AND recording:\""+NetData.EscapeLucene(t.Title)+"\"";
 var data=NetData.Parse(w.DownloadString("https://musicbrainz.org/ws/2/recording/?fmt=json&limit=15&query="+NetData.Encode(q)));
 var exact=new List<Dictionary<string,object>>();foreach(var r in NetData.Arr(data,"recordings")){string ar=String.Concat(NetData.Arr(r,"artist-credit").Select(x=>NetData.S(x,"name")+NetData.S(x,"joinphrase")));if(Audio.Key(ar,NetData.S(r,"title"))==t.Key&&NetData.Number(r,"length")>0&&Math.Abs(NetData.Number(r,"length")/1000-t.Seconds)<=3)exact.Add(r);}
 if(exact.Count!=1)return null;var releases=NetData.Arr(exact[0],"releases").ToList();if(releases.Count!=1)return null;Guid id;if(!Guid.TryParse(NetData.S(releases[0],"id"),out id))return null;byte[] b=w.DownloadData("https://coverartarchive.org/release/"+id.ToString()+"/front-500");if(b.Length>12*1024*1024)return null;using(var m=new MemoryStream(b))using(var img=Image.FromStream(m)){mime=img.RawFormat.Guid==System.Drawing.Imaging.ImageFormat.Png.Guid?"image/png":"image/jpeg";}return b;}
 }
}
public class SpotifyRecord:Wanted {public string Uri="";}
public sealed class SpotifyClient {
 public const string Redirect="http://127.0.0.1:53682/callback";
 string clientId,token;
 public SpotifyClient(string id){clientId=id;}
 static string RandomToken(){byte[] b=new byte[32];using(var r=RandomNumberGenerator.Create())r.GetBytes(b);return Base64(b);}
 static string Base64(byte[] b){return Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');}
 static string Form(params string[] pairs){var vals=new List<string>();for(int i=0;i<pairs.Length;i+=2)vals.Add(NetData.Encode(pairs[i])+"="+NetData.Encode(pairs[i+1]));return String.Join("&",vals);}
 public async Task Login(){if(!System.Text.RegularExpressions.Regex.IsMatch(clientId??"","^[a-zA-Z0-9]{16,64}$"))throw new IOException("Укажите Client ID приложения Spotify в настройках.");string verifier=RandomToken(),state=RandomToken(),challenge;using(var sha=SHA256.Create())challenge=Base64(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
 var listener=new TcpListener(IPAddress.Loopback,53682);listener.Start();try{string auth="https://accounts.spotify.com/authorize?"+Form("client_id",clientId,"response_type","code","redirect_uri",Redirect,"state",state,"code_challenge_method","S256","code_challenge",challenge,"scope","user-library-read playlist-read-private playlist-read-collaborative playlist-modify-private playlist-modify-public");
 Process.Start(new ProcessStartInfo(auth){UseShellExecute=true});string code=null;var deadline=DateTime.UtcNow.AddMinutes(3);
 while(code==null&&DateTime.UtcNow<deadline){var pending=listener.AcceptTcpClientAsync();if(await Task.WhenAny(pending,Task.Delay(Math.Max(1,(int)(deadline-DateTime.UtcNow).TotalMilliseconds)))!=pending)throw new IOException("Время входа истекло.");using(var c=await pending){var stream=c.GetStream();stream.ReadTimeout=5000;var reader=new StreamReader(stream,Encoding.ASCII);string line=await Task.Run(()=>reader.ReadLine());if(String.IsNullOrEmpty(line))continue;var tokens=line.Split(' ');if(tokens.Length<2||tokens[0]!="GET")continue;var uri=new Uri("http://127.0.0.1:53682"+tokens[1]);var q=new Dictionary<string,string>();foreach(var p in uri.Query.TrimStart('?').Split('&')){var a=p.Split(new[]{'='},2);if(a.Length==2)q[Uri.UnescapeDataString(a[0])]=Uri.UnescapeDataString(a[1]);}bool valid=uri.AbsolutePath=="/callback"&&q.ContainsKey("state")&&q["state"]==state;
 string response=valid?"Spotify connected. Return to Music Archive.":"Request is not valid.";
 var bytes=Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/plain; charset=utf-8\r\nConnection: close\r\nContent-Length: "+Encoding.UTF8.GetByteCount(response)+"\r\n\r\n"+response);await stream.WriteAsync(bytes,0,bytes.Length);
 if(valid){if(q.ContainsKey("error"))throw new IOException("Spotify не выдал разрешение.");if(q.ContainsKey("code"))code=q["code"];}}
 }if(code==null)throw new IOException("Вход не завершён.");
 await Task.Run(()=>{using(var w=NetData.Client()){w.Headers[HttpRequestHeader.ContentType]="application/x-www-form-urlencoded";var obj=NetData.Parse(w.UploadString("https://accounts.spotify.com/api/token","POST",Form("grant_type","authorization_code","code",code,"redirect_uri",Redirect,"client_id",clientId,"code_verifier",verifier)));token=NetData.S(obj,"access_token");if(token=="")throw new IOException("Spotify не вернул токен.");}});
 }finally{listener.Stop();}
 }
 Dictionary<string,object> Request(string url,string body=null){if(!url.StartsWith("https://api.spotify.com/v1/",StringComparison.Ordinal))throw new IOException("Некорректный адрес API.");for(int i=0;i<3;i++){try{using(var w=NetData.Client()){w.Headers[HttpRequestHeader.Authorization]="Bearer "+token;if(body==null)return NetData.Parse(w.DownloadString(url));w.Headers[HttpRequestHeader.ContentType]="application/json";return NetData.Parse(w.UploadString(url,"POST",body));}}catch(WebException e){var r=e.Response as HttpWebResponse;if(r!=null&&(int)r.StatusCode==429&&i<2){int delay;if(!Int32.TryParse(r.Headers["Retry-After"],out delay))delay=2;r.Dispose();if(delay>60)throw new IOException("Spotify ограничил частоту запросов. Повторите позже.");Thread.Sleep(Math.Max(1,delay)*1000);continue;}throw;}}throw new IOException("Spotify временно недоступен.");}
 public static string PlaylistId(string value){string s=(value??"").Trim();if(s.StartsWith("spotify:playlist:"))s=s.Substring(17);Uri u;if(Uri.TryCreate(s,UriKind.Absolute,out u)&&u.Host=="open.spotify.com"){var seg=u.AbsolutePath.Trim('/').Split('/');if(seg.Length==2&&seg[0]=="playlist")s=seg[1];}return System.Text.RegularExpressions.Regex.IsMatch(s,"^[A-Za-z0-9]{22}$")?s:"";}
 static SpotifyRecord Track(Dictionary<string,object> item){if(NetData.S(item,"type")!=""&&NetData.S(item,"type")!="track")return null;string title=NetData.S(item,"name"),uri=NetData.S(item,"uri"),artist=String.Join(", ",NetData.Arr(item,"artists").Select(x=>NetData.S(x,"name")));if(title==""||artist=="")return null;return new SpotifyRecord{Artist=artist,Title=title,Seconds=NetData.Number(item,"duration_ms")/1000,Uri=uri,Source="Spotify"};}
 List<SpotifyRecord> Pages(string url){var result=new List<SpotifyRecord>();var seen=new HashSet<string>();while(url!=""&&seen.Add(url)){var obj=Request(url);foreach(var x in NetData.Arr(obj,"items")){var item=NetData.Dict(NetData.Get(x,"item")??NetData.Get(x,"track"));var r=Track(item);if(r!=null)result.Add(r);}url=NetData.S(obj,"next");}return result;}
 public List<SpotifyRecord> Saved(){return Pages("https://api.spotify.com/v1/me/tracks?limit=50");}
 public List<SpotifyRecord> Playlist(string id){return Pages("https://api.spotify.com/v1/playlists/"+id+"/items?limit=50");}
 public SpotifyRecord Search(Track t){string q="artist:"+t.Artist+" track:"+t.Title;var obj=Request("https://api.spotify.com/v1/search?type=track&limit=10&q="+NetData.Encode(q));var results=NetData.Arr(NetData.Dict(NetData.Get(obj,"tracks")),"items").Select(Track).Where(x=>x!=null&&x.Uri.StartsWith("spotify:track:")&&Matching.Exact(t.Artist,t.Title,t.Seconds,x)).GroupBy(x=>x.Uri).Select(x=>x.First()).ToList();return results.Count==1?results[0]:null;}
 public void Add(string id,List<SpotifyRecord> list){for(int i=0;i<list.Count;i+=100){var uris=list.Skip(i).Take(100).Select(x=>x.Uri).ToArray();Request("https://api.spotify.com/v1/playlists/"+id+"/items",new JavaScriptSerializer().Serialize(new{uris=uris}));}}
}
}
