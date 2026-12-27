#:project ../ROMVaultAv/RomVaultAv.csproj
#:package Avalonia.Headless@12.2.2
#:property PublishAot=false
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.Interactivity;
using RomVaultAv.Views;
using RomVaultCore;
using RomVaultCore.RvDB;
AppBuilder.Configure<RomVaultAv.App>().UseHeadless(new AvaloniaHeadlessPlatformOptions()).SetupWithoutStarting();
RepairStatus.InitStatusCheck();
Settings.rvSettings=new Settings {DatRules=new(),DirMappings=new(),IgnoreFilesRegex=new(), DoNotReportFeedback=true};
var root=new RvFile(FileType.Dir){Name="Root",DatStatus=DatStatus.InDatCollect, Tree=new RvTreeRow()};
var sub=new RvFile(FileType.Dir){Name="RomVault",DatStatus=DatStatus.InDatCollect,Tree=new RvTreeRow()};
root.ChildAdd(sub);
var game=new RvFile(FileType.Zip){Name="Game",DatStatus=DatStatus.InDatCollect,Game=new RvGame("Game")};
sub.ChildAdd(game);
for(int i=0;i<2050;i++){
 var f=new RvFile(FileType.FileZip){Name=$"Part.{i:D5}", DatStatus=DatStatus.InDatCollect,Size=187, CRC=new byte[4], SHA1=new byte[20], MD5=new byte[16], AltSize=9, AltSHA1=new byte[20], Merge="m",Status="baddump",CHDVersion=3,ZipFileIndex=i,ZipFileHeaderPosition=1234};
 game.ChildAdd(f,i);
}
using(var w=new BinaryWriter(File.Create("test.cache"))){w.Write(3);root.Write(w);w.Write(0x15a600dda7UL);}
var view=new CacheBrowserWindow("test.cache");
view.Show();
T Ctrl<T>(string name) where T:Control => view.FindControl<T>(name);
void Wait(Func<bool> done){
 for(int i=0;i<2000;i++){Dispatcher.UIThread.RunJobs();if(done()) return; Thread.Sleep(3);}
 throw new Exception("Timeout "+Ctrl<SelectableTextBlock>("Details").Text);
}
void Click(string name){
 var b=Ctrl<Button>(name);
 if(!b.IsEffectivelyEnabled)throw new Exception(name+" disabled");
 b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 Wait(()=>Ctrl<StackPanel>("Navigation").IsEnabled);
}
Wait(()=>Ctrl<StackPanel>("Navigation").IsEnabled);
if (Ctrl<Button>("ToggleFolder").IsEffectivelyEnabled)throw new Exception("unconfigured allowed");
Click("OpenEntry");Click("OpenEntry");
var grid=Ctrl<DataGrid>("Entries");
if(grid.ItemsSource.Cast<CacheEntry>().Count()!=1024)throw new Exception("first");
Click("Next");Click("Next");
if(grid.ItemsSource.Cast<CacheEntry>().Count()!=2 || grid.ItemsSource.Cast<CacheEntry>().Last().Name!="Part.02049")throw new Exception("last");
Click("Previous");Click("Up");Click("Up");view.Close();
using(var b=new CacheBrowser("test.cache",default)) {
 if(b.Root.Missing!=2050) throw new Exception("summary");
 try{b.ReadPage(b.Root,1,default);throw new Exception("bounds");}catch(ArgumentOutOfRangeException){}
}
try{using var cancel=new CacheBrowser("test.cache",new CancellationToken(true));throw new Exception("cancel");}catch(OperationCanceledException){}
using(var f=File.OpenWrite("test.cache"))f.SetLength(f.Length-2);
try{using var bad=new CacheBrowser("test.cache",default);throw new Exception("bad");}catch(EndOfStreamException){}
Console.WriteLine("headless navigation, page boundaries, counts, cancellation, truncated cache OK");
var origdir=Environment.CurrentDirectory;
var sandbox=Directory.CreateTempSubdirectory();
try{
 Environment.CurrentDirectory=sandbox.FullName;
 Settings.rvSettings=Settings.SetDefaults(out _);
 Settings.rvSettings.CacheFile="Configured.cache";
 Directory.CreateDirectory("config");Settings.WriteConfig();
 string path=Path.GetFullPath(Settings.rvSettings.CacheFile);
 DB.Read(new ThreadWorker(null));
 var target=new RvFile(FileType.Dir){Tree=new RvTreeRow(),DatStatus=DatStatus.InDatCollect,Name="Games"};
 DB.DirRoot.Child(0).ChildAdd(target);
 var file=new RvFile(FileType.File){Name="target.bin",Size=9,CRC=[0xcb,0xf4,0x39,0x26]};
 file.FileStatusSet(FileStatus.SizeFromDAT|FileStatus.CRCFromDAT);
 file.SetDatGotStatus(DatStatus.InDatCollect,GotStatus.NotGot);
 target.ChildAdd(file);
 string dest=Path.GetFullPath(file.FullName);
 Directory.CreateDirectory(target.FullName);
 Directory.CreateDirectory("ToSort");
 File.WriteAllText("ToSort/test.bin","123456789");
 DB.Write(); DB.DirRoot=null;
 Environment.CurrentDirectory=origdir;
 view=new CacheBrowserWindow(path); view.Show();
 Wait(()=>Ctrl<StackPanel>("Navigation").IsEnabled);
 if(Environment.CurrentDirectory!=sandbox.FullName)throw new Exception("wrong settings directory");
 grid=Ctrl<DataGrid>("Entries");
 Click("WholeCollection");
 if(!Ctrl<SelectableTextBlock>("SelectionInfo").Text.Contains("ToSort")||!Ctrl<SelectableTextBlock>("SelectionInfo").Text.Contains("RomVault"))throw new Exception("incomplete roots");
 Click("ClearSelection");
 Click("OpenEntry");Click("ToggleFolder");Click("Up");grid.SelectedIndex=1;Click("ToggleFolder");
 Click("Scan");
 if(!File.Exists(path+"Backup") || !Ctrl<SelectableTextBlock>("OperationStatus").Text.Contains("saved"))throw new Exception("scan "+Ctrl<SelectableTextBlock>("OperationStatus").Text);
 Console.WriteLine("headless standalone config and multi-folder scan passed");
 if(!Ctrl<Button>("FindFixes").IsEffectivelyEnabled)throw new Exception("selection not retained");
 void Review(bool accept){
   Ctrl<Button>("FindFixes").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Wait(()=>view.OwnedWindows.Count>0||Ctrl<StackPanel>("Navigation").IsEnabled);
   var dialog=view.OwnedWindows.OfType<CacheRepairWindow>().SingleOrDefault()??throw new Exception("no preview "+Ctrl<SelectableTextBlock>("OperationStatus").Text);
   if(!dialog.FindControl<SelectableTextBlock>("Plan").Text.Contains("Fixable files  1"))throw new Exception("no repair plan");
   dialog.FindControl<Button>(accept?"Apply":"Decline").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Wait(()=>Ctrl<StackPanel>("Navigation").IsEnabled);
 }
 var before=File.ReadAllBytes(path);
 Review(false);
 if(!File.Exists("ToSort/test.bin")||File.Exists(dest)||!before.SequenceEqual(File.ReadAllBytes(path)))throw new Exception("declining changed files");
 Review(true);
 if(!File.Exists(dest)||File.ReadAllText(dest)!="123456789"||!Ctrl<SelectableTextBlock>("OperationStatus").Text.Contains("Repairs saved"))throw new Exception("failed apply "+Ctrl<SelectableTextBlock>("OperationStatus").Text);
 Console.WriteLine("headless preview decline, retry and apply passed");
 view.Close();
} finally {Environment.CurrentDirectory=origdir;sandbox.Delete(true);}
