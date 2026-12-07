using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace MusicArchive {
public class Track {
 public string Path="", Artist="", Title="", Error="", Format="";
 public byte[] Picture; public string Mime="image/jpeg";
 public double Seconds; public int Bitrate; public long Bytes; public bool Tagged, HasPicture;
 public string Name { get {return Artist.Length>0?Artist+" - "+Title:Title;} }
 public string Key {get{return Audio.Key(Artist,Title);}}
}
public static class Audio {
 public static readonly string[] Extensions={".mp3",".flac",".m4a",".aac",".wav",".ogg",".opus",".wma",".aiff"};
 public static string Normalize(string s) {return Regex.Replace((s??"").Normalize(NormalizationForm.FormKC).ToLowerInvariant().Replace('ё','е'),@"\s+"," ").Trim();}
 public static string Artists(string s) {return Regex.Replace((s??"").Trim(),@"\s*/\s*",", ");}
 public static string Key(string a,string t) {return Normalize(Artists(a))+"\u001f"+Normalize(t);}
 public static void Split(string s,out string a,out string t) {int p=s.IndexOf(" - ",StringComparison.Ordinal); if(p<0)p=s.IndexOf(" – ",StringComparison.Ordinal); if(p<0){a="";t=s.Trim();}else{a=Artists(s.Substring(0,p));t=s.Substring(p+3).Trim();}}
 public static string Safe(string s) {foreach(char c in System.IO.Path.GetInvalidFileNameChars())s=s.Replace(c,'_'); s=s.Trim().TrimEnd('.',' '); if(s.Length>175)s=s.Substring(0,175).TrimEnd('.',' '); if(s.Length==0)s="Без названия"; if(Regex.IsMatch(s,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)",RegexOptions.IgnoreCase))s="_"+s; return s;}
 public static bool IsAudio(string p){return Extensions.Contains(System.IO.Path.GetExtension(p).ToLowerInvariant());}
 public static IEnumerable<string> Files(string root){var q=new Stack<string>();q.Push(root);while(q.Count>0){string d=q.Pop();string[] files=new string[0], dirs=new string[0];try{files=Directory.GetFiles(d);dirs=Directory.GetDirectories(d);}catch{}foreach(string p in files)if(IsAudio(p))yield return p;foreach(string p in dirs)try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0)q.Push(p);}catch{}}}
 static byte[] Read(Stream f,int n){byte[] b=new byte[n];int i=0,r;while(i<n&&(r=f.Read(b,i,n-i))>0)i+=r;if(i!=n)throw new EndOfStreamException();return b;}
 static int BE(byte[] b,int p){return (int)(((uint)b[p]<<24)|((uint)b[p+1]<<16)|((uint)b[p+2]<<8)|b[p+3]);}
 static int SS(byte[] b,int p){return (b[p]<<21)|(b[p+1]<<14)|(b[p+2]<<7)|b[p+3];}
 static byte[] BE4(int n){return new[]{(byte)(n>>24),(byte)(n>>16),(byte)(n>>8),(byte)n};}
 static byte[] SS4(int n){return new[]{(byte)((n>>21)&127),(byte)((n>>14)&127),(byte)((n>>7)&127),(byte)(n&127)};}
 static string ASCII(byte[] b,int p,int n){return Encoding.ASCII.GetString(b,p,n);}
 static string Dec(byte[] b,int pos,int len,byte enc){if(len<=0)return "";Encoding e=enc==1?Encoding.Unicode:enc==2?Encoding.BigEndianUnicode:enc==3?Encoding.UTF8:Encoding.GetEncoding(28591);if(enc==1&&len>=2){if(b[pos]==254&&b[pos+1]==255)e=Encoding.BigEndianUnicode;if((b[pos]==254&&b[pos+1]==255)||(b[pos]==255&&b[pos+1]==254)){pos+=2;len-=2;}}return e.GetString(b,pos,len).Trim('\0','\uFEFF',' ' ).Replace("\0",", ");}
 static string Content(byte[] b){return b.Length==0?"":Dec(b,1,b.Length-1,b[0]);}
 static int EndText(byte[] b,int p,bool wide){if(wide){for(;p+1<b.Length;p+=2)if(b[p]==0&&b[p+1]==0)return p+2;}else{for(;p<b.Length;p++)if(b[p]==0)return p+1;}return b.Length;}
 static byte[] Slice(byte[] b,int p,int n){byte[] r=new byte[n];Buffer.BlockCopy(b,p,r,0,n);return r;}
 static void Picture(Track t,byte[] b,bool v2){if(b.Length<5)return;int p=1;string mime;if(v2){mime=ASCII(b,1,3)=="PNG"?"image/png":"image/jpeg";p=4;}else{int k=Array.IndexOf(b,(byte)0,p);if(k<0)return;mime=ASCII(b,p,k-p);p=k+1;}if(p>=b.Length)return;int type=b[p++];p=EndText(b,p,b[0]==1||b[0]==2);if(p<b.Length&&(t.Picture==null||type==3)&&mime.StartsWith("image/")){t.Picture=Slice(b,p,b.Length-p);t.Mime=mime;}}
 static long Mp3(Stream f,Track t){if(f.Length<10)return 0;var h=Read(f,10);if(ASCII(h,0,3)!="ID3"){f.Position=0;return 0;}int size=SS(h,6),v=h[3];if(size<0||size>32*1024*1024||size>f.Length-10)throw new IOException("Некорректный ID3");if(v<2||v>4||(h[5]&128)!=0)throw new IOException("Нестандартный ID3: оставлен без изменений");var b=Read(f,size);int p=0;if((h[5]&64)!=0&&v>=3){if(b.Length<4)throw new IOException("ID3");p=v==3?4+BE(b,0):SS(b,0);}while(p>=0&&p+(v==2?6:10)<=b.Length){int head=v==2?6:10;string id=ASCII(b,p,v==2?3:4);if(id[0]==0)break;int n=v==2?(b[p+3]<<16)|(b[p+4]<<8)|b[p+5]:v==4?SS(b,p+4):BE(b,p+4);if(n<=0||n>b.Length-p-head)break;bool safe=v==2||b[p+9]==0;var data=Slice(b,p+head,n);if(safe){if(id=="TIT2"||id=="TT2")t.Title=Content(data);if(id=="TPE1"||id=="TP1")t.Artist=Content(data);if(id=="APIC"||id=="PIC")Picture(t,data,v==2);}else if(id=="APIC"||id=="TPE1"||id=="TIT2")throw new IOException("Сжатый или нестандартный ID3");p+=head+n;}t.Tagged=t.Artist!=""&&t.Title!="";return 10L+size+((v==4&&(h[5]&16)!=0)?10:0);}
 static void Id3v1(Stream f,Track t){if(f.Length<128)return;f.Position=f.Length-128;var b=Read(f,128);if(ASCII(b,0,3)!="TAG")return;var e=Encoding.GetEncoding(1251);if(t.Title=="")t.Title=e.GetString(b,3,30).Trim('\0',' ');if(t.Artist=="")t.Artist=e.GetString(b,33,30).Trim('\0',' ');}
 static int LE(byte[] b,int p){return BitConverter.ToInt32(b,p);}
 static void Vorbis(byte[] b,Track t){if(b.Length<8)return;int p=4+LE(b,0);if(p<4||p>b.Length-4)return;int count=LE(b,p);p+=4;for(int i=0;i<count&&p<=b.Length-4;i++){int n=LE(b,p);p+=4;if(n<0||n>b.Length-p)break;string s=Encoding.UTF8.GetString(b,p,n);p+=n;int k=s.IndexOf('=');if(k<0)continue;string k2=s.Substring(0,k).ToUpperInvariant(),v=s.Substring(k+1);if(k2=="ARTIST")t.Artist+=(t.Artist==""?"":", ")+v;if(k2=="TITLE")t.Title=v;}}
 class Block {public int Type;public byte[] B;}
 static List<Block> Flac(Stream f,Track t){if(ASCII(Read(f,4),0,4)!="fLaC")throw new IOException("Не FLAC");var l=new List<Block>();bool last=false;do{var h=Read(f,4);last=(h[0]&128)!=0;int ty=h[0]&127,n=(h[1]<<16)|(h[2]<<8)|h[3];var b=Read(f,n);l.Add(new Block{Type=ty,B=b});if(ty==0&&n>=18){int rate=(b[10]<<12)|(b[11]<<4)|(b[12]>>4);long samples=((long)(b[13]&15)<<32)|((long)b[14]<<24)|((long)b[15]<<16)|((long)b[16]<<8)|b[17];if(rate>0)t.Seconds=(double)samples/rate;}if(ty==4)Vorbis(b,t);if(ty==6&&n>=32){try{int type=BE(b,0),ml=BE(b,4),p=8;if(ml<0||ml>n-p-4)continue;string mime=ASCII(b,p,ml);p+=ml;int dl=BE(b,p);p+=4;if(dl<0||dl>n-p-20)continue;p+=dl+16;int z=BE(b,p);p+=4;if(z>0&&z<=n-p&&(t.Picture==null||type==3)){t.Picture=Slice(b,p,z);t.Mime=mime;}}catch{}}}while(!last);t.Tagged=t.Artist!=""&&t.Title!="";return l;}
 public static Track Inspect(string p){var t=new Track{Path=p,Format=System.IO.Path.GetExtension(p).ToLowerInvariant()};try{using(var f=File.OpenRead(p)){t.Bytes=f.Length;if(t.Format==".mp3"){Mp3(f,t);Id3v1(f,t);}else if(t.Format==".flac")Flac(f,t);}}catch(Exception e){t.Error=e.Message;}string a,b;Split(System.IO.Path.GetFileNameWithoutExtension(p),out a,out b);if(t.Artist=="")t.Artist=a;if(t.Title=="")t.Title=b;t.Artist=Artists(t.Artist);if(t.Seconds>0)t.Bitrate=(int)(t.Bytes*8/t.Seconds/1000);return t;}
 static void Put(Stream s,byte[] b){s.Write(b,0,b.Length);}
 static byte[] TextFrame(string s){using(var m=new MemoryStream()){m.WriteByte(1);Put(m,new byte[]{255,254});Put(m,Encoding.Unicode.GetBytes(s));return m.ToArray();}}
 static void Frame(Stream s,string id,byte[] b){Put(s,Encoding.ASCII.GetBytes(id));Put(s,BE4(b.Length));Put(s,new byte[2]);Put(s,b);}
 static byte[] CoverFrame(Track t){using(var m=new MemoryStream()){m.WriteByte(0);Put(m,Encoding.ASCII.GetBytes(t.Mime));m.WriteByte(0);m.WriteByte(3);m.WriteByte(0);Put(m,t.Picture);return m.ToArray();}}
 static byte[] Comments(Track t){using(var m=new MemoryStream()){byte[] vendor=Encoding.UTF8.GetBytes("MusicArchive");Put(m,BitConverter.GetBytes(vendor.Length));Put(m,vendor);Put(m,BitConverter.GetBytes(2));foreach(string s in new[]{"ARTIST="+t.Artist,"TITLE="+t.Title}){var b=Encoding.UTF8.GetBytes(s);Put(m,BitConverter.GetBytes(b.Length));Put(m,b);}return m.ToArray();}}
 static byte[] FlacPic(Track t){using(var m=new MemoryStream()){Put(m,BE4(3));var b=Encoding.ASCII.GetBytes(t.Mime);Put(m,BE4(b.Length));Put(m,b);Put(m,BE4(0));int w=0,h=0;try{using(var im=System.Drawing.Image.FromStream(new MemoryStream(t.Picture))){w=im.Width;h=im.Height;}}catch{}Put(m,BE4(w));Put(m,BE4(h));Put(m,BE4(24));Put(m,BE4(0));Put(m,BE4(t.Picture.Length));Put(m,t.Picture);return m.ToArray();}}
 public static bool Editable(Track t){return (t.Format==".mp3"||t.Format==".flac")&&t.Error=="";}
 public static void WriteClean(Track t,string destination){if(!Editable(t))throw new IOException("Формат или теги не поддерживаются для записи");if(t.Artist.Trim()==""||t.Title.Trim()=="")throw new IOException("Заполните исполнителя и название");if(t.Picture!=null&&t.Picture.Length>12*1024*1024)throw new IOException("Обложка больше 12 МБ");string tmp=destination+".partial-"+Guid.NewGuid().ToString("N");try{using(var f=File.OpenRead(t.Path))using(var o=new FileStream(tmp,FileMode.CreateNew)){if(t.Format==".mp3"){long start=Mp3(f,new Track());long end=f.Length;if(end>=128){f.Position=end-128;if(ASCII(Read(f,3),0,3)=="TAG")end-=128;}if(end>=32){f.Position=end-32;var ape=Read(f,32);if(ASCII(ape,0,8)=="APETAGEX"){int n=LE(ape,12);if(n>=32&&n<=end-start){end-=n;if(end>=start+32){f.Position=end-32;if(ASCII(Read(f,8),0,8)=="APETAGEX")end-=32;}}}}if(end<=start)throw new IOException("Нет аудиоданных");using(var m=new MemoryStream()){Frame(m,"TPE1",TextFrame(t.Artist));Frame(m,"TIT2",TextFrame(t.Title));if(t.Picture!=null)Frame(m,"APIC",CoverFrame(t));Put(o,new byte[]{73,68,51,3,0,0});Put(o,SS4((int)m.Length));m.Position=0;m.CopyTo(o);}f.Position=start;byte[] buf=new byte[65536];while(f.Position<end){int n=f.Read(buf,0,(int)Math.Min(buf.Length,end-f.Position));if(n<=0)throw new EndOfStreamException();o.Write(buf,0,n);}}else{var blocks=Flac(f,new Track()).Where(x=>x.Type!=4&&x.Type!=6&&x.Type!=1).ToList();blocks.Add(new Block{Type=4,B=Comments(t)});if(t.Picture!=null)blocks.Add(new Block{Type=6,B=FlacPic(t)});Put(o,Encoding.ASCII.GetBytes("fLaC"));for(int i=0;i<blocks.Count;i++){var b=blocks[i];int n=b.B.Length;if(n>0xffffff)throw new IOException("Слишком большой блок");Put(o,new[]{(byte)(b.Type|(i==blocks.Count-1?128:0)),(byte)(n>>16),(byte)(n>>8),(byte)n});Put(o,b.B);}f.CopyTo(o);}o.Flush(true);}File.Move(tmp,destination);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
 public static string Hash(string path){using(var h=SHA256.Create())using(var f=File.OpenRead(path))return Convert.ToBase64String(h.ComputeHash(f));}
 public static bool EqualFiles(string a,string b){return new FileInfo(a).Length==new FileInfo(b).Length&&Hash(a)==Hash(b);}
 public static void CopySafe(string a,string b){string tmp=b+".partial-"+Guid.NewGuid().ToString("N");try{File.Copy(a,tmp);if(!EqualFiles(a,tmp))throw new IOException("Контрольная сумма копии не совпадает");File.Move(tmp,b);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
}
}
