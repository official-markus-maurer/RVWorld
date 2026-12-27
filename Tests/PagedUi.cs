#:project ../ROMVaultAv/RomVaultAv.csproj
#:package Avalonia.Headless@12.2.2
#:property PublishAot=false
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using RomVaultAv.Views;
using RomVaultAv.ViewModels;
using RomVaultCore;
using RomVaultCore.RvDB;

AppBuilder.Configure<RomVaultAv.App>().UseHeadless(new AvaloniaHeadlessPlatformOptions()).SetupWithoutStarting();
string cwd = Environment.CurrentDirectory;
var tmp = Directory.CreateTempSubdirectory();
try
{
    Environment.CurrentDirectory = tmp.FullName;
    Settings.checkdirs();
    Settings.rvSettings = Settings.SetDefaults(out _);
    RepairStatus.InitStatusCheck();
    DB.Read(new ThreadWorker(null));
    var rom=DB.DirRoot.Child(0);
    var ts=DB.DirRoot.Child(1);
    var dir=new RvFile(FileType.Dir){Tree=new RvTreeRow(),DatStatus=DatStatus.InDatCollect,Name="Games"};
    rom.ChildAdd(dir);
    var file=new RvFile(FileType.File){Name="target.bin", Size=9,CRC=[0xcb,0xf4,0x39,0x26]};
    file.FileStatusSet(FileStatus.SizeFromDAT|FileStatus.CRCFromDAT);
    file.SetDatGotStatus(DatStatus.InDatCollect,GotStatus.NotGot);
    dir.ChildAdd(file);
    string destination=file.FullName;
    Directory.CreateDirectory(dir.FullName);
    Directory.CreateDirectory(ts.FullName);
    File.WriteAllText(Path.Combine(ts.FullName,"source.bin"),"123456789");
    var other=new RvFile(FileType.Dir){Tree=new RvTreeRow(),Name="Z",DatStatus=DatStatus.InDatCollect};
    other.Tree.SetChecked(RvTreeRow.TreeSelect.UnSelected,true);
    rom.ChildAdd(other);
    var game=new RvFile(FileType.Zip){Name="Archive",DatStatus=DatStatus.InDatCollect,Game=new RvGame("Archive")};
    other.ChildAdd(game);
    for(int i=0;i<2050;i++){
        var f=new RvFile(FileType.FileZip){Name=$"Part.{i:D5}", DatStatus=DatStatus.InDatCollect,Size=187, CRC=BitConverter.GetBytes(i+80000), SHA1=new byte[20], MD5=new byte[16], AltSize=9, AltSHA1=new byte[20], Merge="m",Status="baddump",CHDVersion=3,ZipFileIndex=i,ZipFileHeaderPosition=1234};
        game.ChildAdd(f,i);
    }
    DB.Write(); DB.DirRoot=null;
    var vm=new MainWindowViewModel();
    void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    void Wait(Func<bool> done){
        for(int i=0;i<5000;i++){
            Dispatcher.UIThread.RunJobs();
            if(done())return;
            Thread.Sleep(3);
        }
        throw new Exception("Timeout " + (vm.ScanRomsWindow?.DataContext as ProgressWindowViewModel)?.Line1+" "+(vm.FindFixesWindow?.DataContext as ProgressWindowViewModel)?.Line1+" "+(vm.FixFilesWindow?.DataContext as ProgressWindowFixViewModel)?.Line1);
    }
    var load=vm.LoadAsync(new Progress<string>(Console.WriteLine));
    Wait(()=>load.IsCompleted);load.GetAwaiter().GetResult();
    Check(DB.UsesFilePages && vm.Tree.Children.Count==2,"normal load");
    var window=new MainWindowView{DataContext=vm};window.Show();
    var folder=vm.Tree.Children[0].Children[1];
    vm.Tree.SelectedNode=folder;vm.Tree.OnRowSelected(folder);
    vm.GameGrid.SelectedGame=vm.GameGrid.Games.Single();
    Check(vm.RomGrid.Roms.Count==2050 && vm.RomGrid.Roms.Last().rName.StartsWith("Part.02049") && vm.RomGrid.Roms[0].tFile.ZipFileIndex==0,"archive grid");
    Console.WriteLine("Normal window, tree, game grid and archive paging passed");
    var selected=vm.Tree.Children[0].Children[0];
    vm.Tree.SelectedNode=selected;vm.Tree.OnRowSelected(selected);
    vm.TopMenu.ScanRomsLevel2Command.Execute(null);
    Wait(()=>!vm.Working);
    Check(vm.Tree.SelectedNode?.Name.StartsWith("Games")==true,"selection after scan");
    Check(DB.DirRoot.Child(1).ChildCount==1,"source scan");
    vm.TopMenu.FindFixesCommand.Execute(null);
    Wait(()=>!vm.Working);
    Check(DB.DirRoot.DirStatus.CountCanBeFixed()==1 && !File.Exists(destination),"preview");
    Check(vm.RomGrid.Roms.Single().tFile.RepStatus==RepStatus.CanBeFixed,"preview grid");
    vm.Tree.Children[0].Children[0].SetChecked(false,true);
    Check(DB.DirRoot.DirStatus.CountCanBeFixed()==0,"stale fixes");
    vm.Tree.Children[0].Children[0].SetChecked(true,true);
    vm.FindFixes();Wait(()=>!vm.Working);
    vm.Tree.Children[0].Children[1].IsExpanded=false;
    vm.FixFiles(true);Wait(()=>!vm.Working);
    Check(File.ReadAllText(destination)=="123456789","bytes");
    Check(!vm.Tree.Children[0].Children[1].IsExpanded,"expansion during preview");
    Check(vm.RomGrid.Roms.Single().tFile.RepStatus==RepStatus.Correct,"correct grid");
    Console.WriteLine("Scan, find, selection invalidation, retry, fix and post-save selection passed");
    vm.AddToSort(Directory.CreateDirectory("extra").FullName);
    Check(vm.Tree.Children.Count==3 && DB.DirRoot.Child(0).Child(1).Child(0).Child(2049).Name=="Part.02049","metadata save");
    DB.Read(new ThreadWorker(null));
    Check(DB.DirRoot.Child(0).Child(0).Child(0).GotStatus==GotStatus.Got && DB.DirRoot.Child(1).ChildCount==0 && DB.DirRoot.ChildCount==3,"standard reader");
    Console.WriteLine("ToSort addition and original v3 reader passed");
    window.Hide();
}
finally { Environment.CurrentDirectory=cwd;tmp.Delete(true); }
