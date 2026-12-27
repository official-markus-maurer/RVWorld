#:project ../RomVaultCore/RomVaultCore.csproj
#:property PublishAot=false
using RomVaultCore;
using RomVaultCore.RvDB;
using RomVaultCore.Scanner;

string previous = Environment.CurrentDirectory;
var temp = Directory.CreateTempSubdirectory();
try
{
    Environment.CurrentDirectory = temp.FullName;
    Settings.rvSettings = Settings.SetDefaults(out _);
    var path = Settings.rvSettings.CacheFile;
    RepairStatus.InitStatusCheck();
    DB.Read(new ThreadWorker(null));
    var rom = DB.DirRoot.Child(0);
    var ts = DB.DirRoot.Child(1);
    Directory.CreateDirectory(rom.FullName);
    foreach (string dir in new[] { "Used", "Untracked", "Keep" })
    {
        string p = Directory.CreateDirectory(Path.Combine(ts.FullName,dir)).FullName;
        File.WriteAllText(Path.Combine(p,"source.bin"),dir);
        if (dir == "Keep") File.WriteAllText(Path.Combine(p,"spare.bin"),"unrelated");
    }
    FileScanning.EScanLevel=EScanLevel.Level2;
    new ThreadWorker(FileScanning.ScanFiles).Start();
    RvFile Folder(RvFile parent, string name, bool locked=false)
    {
        var node = new RvFile(FileType.Dir) { Name=name, FileName=name.ToLowerInvariant(), Tree=new RvTreeRow() };
        if (locked) node.Tree.SetChecked(RvTreeRow.TreeSelect.Locked,true);
        node.SetDatGotStatus(DatStatus.InDatCollect, GotStatus.Got);
        parent.ChildAdd(node);
        Directory.CreateDirectory(node.FullNameCase);
        return node;
    }
    var set = Folder(Folder(rom,"Library"),"Sets");
    Folder(rom,"Locked",true);
    for (int i=0; i<ts.ChildCount; i++)
    {
        var folder = ts.Child(i);
        var source = folder.Child(0);
        if (source.Name!="source.bin") throw new Exception("wrong fixture order");
        var target=new RvFile(FileType.File){Name=folder.Name+".bin",Size=source.Size,CRC=source.CRC};
        target.FileStatusSet(FileStatus.CRCFromDAT | FileStatus.SizeFromDAT);
        target.SetDatGotStatus(DatStatus.InDatCollect,GotStatus.NotGot);
        set.ChildAdd(target);
    }
    File.WriteAllText(Path.Combine(ts.FullName,"Untracked","external.txt"),"untouched");
    DB.Write();
    DB.DirRoot=null;
    using var browser=new CacheBrowser(path,default);
    var roots=browser.ReadPage(browser.Root,0,default);
    browser.FindAndFix(roots,s=>{
        Console.WriteLine(s);
        if (!s.Contains("Folder renames  2")||!s.Contains("Fixable files  3"))throw new Exception("preview");
        return false;
    },default);
    bool Named(string p,string name) => Directory.GetDirectories(p).Any(d=>Path.GetFileName(d)==name);
    if (!Named(rom.FullName,"library") || !Named(ts.FullName,"Used")) throw new Exception("decline");
    using var updated=browser.FindAndFix(roots,_=>true,default);
    if (!Named(rom.FullName,"Library") || !Named(set.Parent.FullName,"Sets") || !Named(rom.FullName,"locked")) throw new Exception("rename");
    foreach (var dir in new[]{"Used","Keep","Untracked"})
        if(File.ReadAllText(Path.Combine(set.FullName,dir+".bin"))!=dir)throw new Exception("repair");
    if (Named(ts.FullName,"Used") || !File.Exists(Path.Combine(ts.FullName,"Keep","spare.bin")) ||
        File.ReadAllText(Path.Combine(ts.FullName,"Untracked","external.txt"))!="untouched") throw new Exception("cleanup");
    DB.Read(new ThreadWorker(null));
    if (DB.DirRoot.Child(1).ChildCount!=2 || !string.IsNullOrEmpty(DB.DirRoot.Child(0).Child(0).FileName) ||
        DB.DirRoot.Child(0).Child(1).FileName!="locked") throw new Exception("cache mismatch");
    Console.WriteLine("Nested folder casing, locks, emptied directories, deferred siblings and uncached files passed");
}
finally { Environment.CurrentDirectory=previous; temp.Delete(true); }
