using System;
using System.IO;
using System.Linq;
using System.Text;
namespace MusicArchive {
public static class SelfTest {
 static void Check(bool b,string msg){if(!b)throw new Exception(msg);}
 public static int Run(){string dir=Path.Combine(Path.GetTempPath(),"musicarchive-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);try{
  Check(Audio.Key("А/Б","Песня")==Audio.Key("А, Б","песня"),"artists");Check(Audio.Key("X","Song")!=Audio.Key("X","Song (Live)"),"versions");string a,t;Audio.Split("Артист - Трек - версия",out a,out t);Check(a=="Артист"&&t=="Трек - версия","split");
  Check(Matching.ParseSeconds("3:15",false)==195,"duration mm:ss");Check(Matching.ParseSeconds("8000",true)==8,"duration ms");Check(Matching.Status("x",0,new Wanted[0],false)=="Не проверено","unknown snapshot");var w=new Wanted{Artist="Artist",Title="Song",Seconds=120};Check(Matching.Status(w.Key,123,new[]{w},true)=="Есть","duration tolerance");Check(Matching.Status(w.Key,124,new[]{w},true)=="Версия?","different version");Check(SpotifyClient.PlaylistId("https://open.spotify.com/playlist/1234567890123456789012?si=x")=="1234567890123456789012","playlist ID");var fp=Enumerable.Repeat((uint)0x12345678,30).ToArray();Check(FingerprintService.Similarity(fp,fp)==1,"fingerprint equality");Check(FingerprintService.Similarity(fp,fp.Select(x=>~x).ToArray())==0,"fingerprint mismatch");
  string source=Path.Combine(dir,"Artist - Song.mp3"),dest=Path.Combine(dir,"out.mp3");byte[] audio=Enumerable.Range(0,5000).Select(i=>(byte)(i%255)).ToArray();File.WriteAllBytes(source,audio);var track=Audio.Inspect(source);Check(track.Artist=="Artist"&&track.Title=="Song","filename");track.Artist="Исполнитель, Друг";track.Title="Композиция";Audio.WriteClean(track,dest);var read=Audio.Inspect(dest);Check(read.Artist==track.Artist&&read.Title==track.Title&&read.Tagged,"ID3 roundtrip");Check(File.ReadAllBytes(dest).Skip((int)(new FileInfo(dest).Length-audio.Length)).SequenceEqual(audio),"audio unchanged");Check(File.ReadAllBytes(source).SequenceEqual(audio),"original unchanged");string copy=Path.Combine(dir,"copy.mp3");Audio.CopySafe(dest,copy);Check(Audio.EqualFiles(dest,copy),"copy hash");bool blocked=false;try{Audio.CopySafe(source,copy);}catch(IOException){blocked=true;}Check(blocked&&Audio.EqualFiles(dest,copy),"overwrite blocked");
  File.WriteAllText(Path.Combine(dir,"ok.txt"),"OK");return 0;
 }catch(Exception e){File.WriteAllText(Path.Combine(Path.GetTempPath(),"MusicArchive-test-error.txt"),e.ToString());return 1;}finally{Directory.Delete(dir,true);}}
}
}
