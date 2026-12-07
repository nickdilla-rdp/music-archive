using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Threading;
[assembly: AssemblyTitle("Music Archive Setup")]
namespace MusicArchiveInstaller {
 static class Setup {
  static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","MusicArchive");
  static string app=Path.Combine(root,"MusicArchive.exe");
  static string start=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Music Archive.lnk");
  static string uninstall=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\MusicArchive";
  [STAThread] static void Main(string[] args){Application.EnableVisualStyles();try{
   if(args.Contains("--uninstall")){Remove();return;}
   if(!args.Contains("--silent")&&MessageBox.Show("Установить Music Archive для текущего пользователя?\n\nМузыка, настройки и списки не будут изменены.","Music Archive • Установка",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
   Directory.CreateDirectory(root);
   string tmp=Path.Combine(root,"MusicArchive.new-"+Guid.NewGuid().ToString("N")+".exe");
   using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("MusicArchive.exe")){if(s==null)throw new IOException("В установщике отсутствует приложение.");using(var f=File.Create(tmp))s.CopyTo(f);}
   try{for(int i=0;;i++){try{if(File.Exists(app)){if(File.Exists(app+".old"))File.Delete(app+".old");File.Replace(tmp,app,app+".old");}else File.Move(tmp,app);break;}catch(IOException){if(i>=50)throw new IOException("Закройте Music Archive и повторите установку.");Thread.Sleep(200);}}}finally{if(File.Exists(tmp))File.Delete(tmp);}
   string self=Assembly.GetExecutingAssembly().Location,un=Path.Combine(root,"MusicArchive-Setup.exe");if(!String.Equals(self,un,StringComparison.OrdinalIgnoreCase))File.Copy(self,un,true);
   dynamic ws=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));dynamic sc=ws.CreateShortcut(start);sc.TargetPath=app;sc.WorkingDirectory=root;sc.Description="Music Archive";sc.Save();
   using(var k=Registry.CurrentUser.CreateSubKey(uninstall)){k.SetValue("DisplayName","Music Archive");k.SetValue("DisplayVersion",FileVersionInfo.GetVersionInfo(app).FileVersion??"0.1.0");k.SetValue("Publisher","Music Archive");k.SetValue("InstallLocation",root);k.SetValue("DisplayIcon",app);k.SetValue("UninstallString","\""+un+"\" --uninstall");k.SetValue("NoModify",1,RegistryValueKind.DWord);k.SetValue("NoRepair",1,RegistryValueKind.DWord);}
   if(!args.Contains("--silent")){MessageBox.Show("Music Archive установлен. Ярлык есть в меню Пуск.","Готово",MessageBoxButtons.OK,MessageBoxIcon.Information);Process.Start(app);}
  }catch(Exception e){MessageBox.Show(e.Message,"Ошибка установки",MessageBoxButtons.OK,MessageBoxIcon.Error);Environment.ExitCode=1;}}
  static void Remove(){if(MessageBox.Show("Удалить программу? Музыкальные файлы и настройки останутся.","Music Archive",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   if(File.Exists(app))File.Delete(app);if(File.Exists(app+".old"))File.Delete(app+".old");if(File.Exists(start))File.Delete(start);Registry.CurrentUser.DeleteSubKeyTree(uninstall,false);MessageBox.Show("Приложение удалено. Настройки сохранены.");}
 }
}
