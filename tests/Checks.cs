using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskFolder
{
    static class Checks
    {
        static int count;
        static string Config => Path.Combine(Store.Data, "config.xml");
        static void Expect(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            Console.WriteLine("PASS " + (++count) + " " + label);
        }
        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                if (!Path.GetFileName(Store.Root).StartsWith("DeskFolder-check-") || Directory.Exists(Store.Data)) throw new Exception("Use tests/Run.ps1 in an empty test directory.");
                if (args.Length == 1)
                {
                    Directory.CreateDirectory(Store.Data);
                    File.Copy(args[0],Config);
                    var prior = Store.ReadXml(Config);
                    var migrated = Store.Load();
                    bool v1 = prior.Root.Attribute("format") == null;
                    migrated.Save(false);
                    var again = Store.Load();
                    Expect(!v1 || XNode.DeepEquals(prior,Store.ReadXml(Config+".v1")), "original v1 configuration retained");
                    Expect(migrated.Cats.Count == prior.Root.Elements("category").Count() &&
                        migrated.All.Count() == prior.Descendants("item").Count() &&
                        again.All.Select(i => i.Id).SequenceEqual(migrated.All.Select(i => i.Id)), "local configuration copy round-trip");
                    return 0;
                }
                // 共用的界面对象可能先被后台线程创建。这里故意让它们全在别的线程上创建，界面线程再用，不能出错
                var made=new System.Threading.ManualResetEvent(false);
                var early=new System.Threading.Thread(()=>{ try { foreach (var type in typeof(App).Assembly.GetTypes()) if (!type.ContainsGenericParameters) System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(type.TypeHandle); } finally { made.Set(); } System.Threading.Thread.Sleep(-1); }) { IsBackground=true };
                early.SetApartmentState(System.Threading.ApartmentState.STA);early.Start();made.WaitOne();
                Run();
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }

        static void Run()
        {
            var st = App.Store = Store.Load();
            Expect(st.FirstRun && st.Cats.Count == 5,"first run");
            var a = st.Cats[0]; var b = st.Cats[1];
            var first = st.Add(a,"shell:one",false); first.Name = "微信"; first.Alias = "chat"; first.Index();
            var second = st.Add(a,"shell:two",false); second.Name = "Visual Studio Code"; second.Index();
            var third = st.Add(a,"shell:three",false);
            st.Save();
            Expect(Finder.Score(first,"weixin") < 99 && Finder.Score(first,"wx") < 99 && Finder.Score(first,"chat")==0,"pinyin, initials and alias");
            Expect(Finder.Score(second,"vsc") < 99 && Finder.Score(second,"xyz")==99,"fuzzy search");
            var pair = new List<Item>{ first,second };
            Expect(!st.Reorder(a,pair,first,new Item { Guest=true }) && a.Items.Count==3,"reject temporary drop target");
            Expect(st.Reorder(a,pair,first,third) && a.Items.First()==third,"reorder multiple");
            st.Save(); st.MoveTo(pair,b);
            Expect(a.Items.Count==1 && b.Items.Count==2,"move across folders");
            st.RemoveItems(pair); Expect(st.All.Count()==1 && st.CanUndo,"batch removal");
            Expect(st.Undo() && st.All.Count()==3 && !st.CanUndo,"one-step undo");
            st=App.Store=Store.Load();
            a=st.Cats[0]; b=st.Cats[1]; first=b.Items.First();
            st.SetLayout(a.Id,"screen1",4,2); st.SetLayout(a.Id,"screen2",8,3);
            st.Single=true; st.Wheel=true; st.Exclude="Editor.exe, abc.exe"; st.Remember("Work");
            st.MoveTo(new[]{ first },a); st.Single=false; st.Remember("Play");
            var extra=st.Add(a,"shell:four",false); st.Save();
            st=App.Store=Store.Load(); st.Activate(st.Modes.First());
            Expect(st.Single && st.Wheel && st.Cats[1].Items.Any(i=>i.Id==first.Id) && st.All.Any(i=>i.Id==extra.Id),"workspace keeps new entries");
            Expect(st.Layout(a.Id,"screen1").cols==4 && st.Layout(a.Id,"screen2").rows==3 && st.Layout(a.Id,"unknown").rows==0,"monitor layouts");
            Expect(st.Excluded(@"C:\Tools\EDITOR.exe") && !st.Excluded(@"C:\myeditor.exe"),"exact taskbar exclusions");
            string Shortcut(string sub)
            {
                var path=Path.Combine(Directory.CreateDirectory(Path.Combine(Store.Root,sub)).FullName,"Editor.url");
                File.WriteAllText(path,"URL=about:blank#"+sub);
                return path;
            }
            a=st.Cats[0];
            var old=st.Add(a,Shortcut("a"),false);
            var group=st.Add(a,"set:test",false); group.Delay=3200;
            group.Set=new List<string>{ old.Id,extra.Id }; st.Save();
            st.RemoveItems(new[]{old});var next=st.Add(a,Shortcut("b"),false);st.Save();
            var saved=Store.Load().All.Single(i=>i.Set!=null);
            Expect(saved.Set.SequenceEqual(new[]{extra.Id}) && saved.Delay==3200,"same-name shortcut does not replace a launch-set member");
            var legacy=XDocument.Parse("<deskfolder><category name='X' id='x' icon='x.ico'><item name='A' path='shell:a'/><item name='B' path='set:b'><open path='shell:a'/></item></category></deskfolder>");
            var migrated=Store.Inspect(legacy);
            Expect(migrated.All.Last().Set.Single()==migrated.All.First().Id,"legacy path to permanent ID");
            var path=Path.Combine(Store.Root,"missing.txt");
            var orphan=st.Add(a,path,false);
            Expect(Store.Broken(orphan),"broken path detection");
            st.RepairItem(orphan,Shortcut("c")); Expect(!Store.Broken(orphan),"relink in place");
            for(int n=0;n<5;n++) { st.Gap=n*4; st.Save(); }
            Expect(new[]{"bak","bak2","bak3"}.All(e=>Store.Inspect(Store.ReadXml(Config+"."+e)).Cats.Count==5),"three readable rotations");
            var lastBackup=File.ReadAllText(Config+".bak");
            st.RecordUse(group);
            Expect(Store.Load().All.First(i=>i.Id==group.Id).Last>0 && File.ReadAllText(Config+".bak")==lastBackup, "recents preserve organization backups");
            st.MaxRows=4; st.Glide=false; st.Save(); lastBackup=File.ReadAllText(Config+".bak");
            st.RememberHub(b.Id); var hub=Store.Load();
            Expect(hub.HubCat.Id==b.Id && hub.MaxRows==4 && !hub.Glide && File.ReadAllText(Config+".bak")==lastBackup,"single-button window remembers its place without using a backup slot");
            st.RememberHub("gone"); Expect(Store.Load().HubCat==null || Store.Load().HubCat.Id==Store.Load().Cats[0].Id,"missing category falls back to the first");
            st.MaxRows=0; st.Glide=true; st.RememberHub(st.Cats[0].Id);
            st.WriteTaskbarLinks(); var hubLink=Path.Combine(Store.TaskbarDir,L.AppName+".lnk");
            Expect(File.Exists(hubLink) && Shell.Arguments(hubLink)=="--hub" && st.Cats.All(c=>File.Exists(Path.Combine(Store.TaskbarDir,c.Name+".lnk"))),"single button is written next to the category links");
            foreach (var logo in Store.Logos) { st.SetHubIcon(logo[0]=="" ? "" : "logo:"+logo[0]); if (!File.Exists(st.HubIconPath) || Ui.Ico(st.HubIconPath,16).PixelWidth!=16) throw new Exception(logo[0]); }
            var chosen=Store.Load(); Expect(chosen.HubLook=="logo:rack" && chosen.HubIconPath==st.HubIconPath && chosen.HubIconPath!=Store.LogoPath,"ten logos, main button icon is saved");
            st.SetHubIcon("archive|蓝"); st.SetStyle("tile"); Expect(st.HubLook=="archive|蓝" && File.Exists(st.HubIconPath),"library icon for the main button follows the style");
            File.WriteAllText(Config,"<bad");
            st=App.Store=Store.Load(); st.Save();
            Expect(Store.Inspect(Store.ReadXml(Config+".bak")).Cats.Count==5,"preserve fallback on first save");
            var archive=Path.Combine(Store.Root,"ok.deskfolder"); Backup.Save(archive);
            Expect(Backup.Stage(archive),"backup staged"); Backup.Swap();
            st=App.Store=Store.Load();
            Expect(!st.FirstRun && Directory.Exists(Backup.Old) && st.Modes.Count==2,"backup restored with profiles");
            Expect(st.HubLook=="archive|蓝" && st.HubIconPath!=Store.LogoPath,"main button icon is part of the backup");
            var bad=Path.Combine(Store.Root,"corrupt.deskfolder");
            using (var z=ZipFile.Open(bad,ZipArchiveMode.Create))
            using (var writer=new StreamWriter(z.CreateEntry("config.xml").Open()))
                writer.Write("<deskfolder><category id='c' name='Bad' icon='c.ico'><item name='no path'/></category></deskfolder>");
            Expect(!Backup.Stage(bad),"reject malformed backup");
            Directory.CreateDirectory(Store.Data+".new"); Backup.Swap();
            Expect(!Store.Load().FirstRun && File.Exists(Config),"ignore interrupted extraction");
            var desktop = Directory.CreateDirectory(Path.Combine(Store.Root,"desktop")).FullName;
            var url = Path.Combine(desktop,"Sample.url");
            File.WriteAllText(url,"URL=about:blank#before");
            st.SyncDirectories(new[]{desktop});
            var tracked = st.All.Single(x=>x.Source==url);
            var before = tracked.Path;
            string remote = Path.Combine(Store.Root,"old-desktop");
            var relocated = new XDocument(new XElement("deskfolder",new XElement("item",new XAttribute("path",remote))));
            Backup.Rebase(relocated, new XElement("locations",new XElement("folder",new XAttribute("id","DesktopDirectory"),remote)));
            Expect((string)relocated.Root.Element("item").Attribute("path")==Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"rebase known folder on another computer");
            File.WriteAllText(url,"URL=about:blank#after");
            st.SyncDirectories(new[]{desktop});
            Expect(Shell.Target(tracked.Path)=="about:blank#after" && Shell.Target(before)=="about:blank#before","target refresh preserves previous copy");
            var fake = Path.Combine(Store.Root,"update.test");
            File.WriteAllText(fake,"new"); File.WriteAllText(fake+".old","old");
            Expect(!Updater.RestorePrevious(fake),"no rollback of confirmed build");
            File.WriteAllText(fake+".pending","pending");
            Expect(Updater.RestorePrevious(fake) && File.ReadAllText(fake)=="old" && !File.Exists(fake+".pending"),"rollback unconfirmed build");
            var link=Path.Combine(Store.Root,"test.lnk");
            Shell.CreateLink(link,Updater.ExePath,"--open game",Updater.ExePath,"Test","DeskFolder.game");
            Expect(Shell.Arguments(link)=="--open game" && string.Equals(Shell.Target(link),Updater.ExePath,StringComparison.OrdinalIgnoreCase),"Windows Shell shortcut round trip");
            var acquired=Apps.Find(L.T("文档","documents"),new HashSet<string>());
            Expect(acquired.Any(i=>i.Folder),"known folder search");
            var start=(List<Item>)typeof(Apps).GetMethod("Shelf", BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
            if (start.Count==0) start=(List<Item>)typeof(Apps).GetMethod("Menu",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
            Expect(start.Any(i=>i.Found && !string.IsNullOrWhiteSpace(i.Key)),"Windows Start menu indexing");
            var backupCorruptAfterStaging=Path.Combine(Store.Root,"pending.deskfolder");
            Backup.Save(backupCorruptAfterStaging);
            Expect(Backup.Stage(backupCorruptAfterStaging),"stage second valid backup");
            File.WriteAllText(Path.Combine(Store.Data+".new","config.xml"),"<bad");
            bool aborted = false;
            try { Backup.Swap(); } catch(InvalidDataException) { aborted=true; }
            Expect(aborted && !Store.Load().FirstRun,"retain data if staged content changes before restart");
            var missingAsset=Path.Combine(Store.Root,"incomplete.deskfolder");
            using (var z=ZipFile.Open(missingAsset,ZipArchiveMode.Create)) z.CreateEntryFromFile(Config,"config.xml");
            Expect(!Backup.Stage(missingAsset),"reject backup missing referenced assets");
            var badConfig=Store.ReadXml(Config);
            badConfig.Root.SetAttributeValue("format",3);
            badConfig.Save(Config);
            bool blocked=false;
            try { Store.Load(); } catch (NotSupportedException) { blocked=true; }
            Expect(blocked,"newer format never overwritten by older backup");
            badConfig.Root.SetAttributeValue("format",2);badConfig.Save(Config);
            UiChecks();
        }

        static void UiChecks()
        {
            var app=new App { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            using (var stream=typeof(App).Assembly.GetManifestResourceStream("Theme.xaml"))
                app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
            const BindingFlags priv=BindingFlags.NonPublic|BindingFlags.Instance;
            foreach (var lang in new[]{"zh","en"})
            {
                L.Code=lang; App.Store.Theme=lang=="zh"?"dark":"light";app.ApplyTheme();
                var window=new SettingsWindow();
                foreach (var name in new[]{"LookPage","UsePage","KeepPage","TweakPage"})
                {
                    var el=(FrameworkElement)typeof(SettingsWindow).GetMethod(name,priv).Invoke(window,null);
                    var host=new Border { Background=(Brush)app.Resources["Page"], Child=el, Padding=new Thickness(15) };
                    host.Measure(new Size(505,double.PositiveInfinity));host.Arrange(new Rect(host.DesiredSize));host.UpdateLayout();
                    Expect(host.ActualWidth>0 && host.ActualHeight>0,lang+" "+name);
                    var bmp=new RenderTargetBitmap((int)host.ActualWidth+1,(int)host.ActualHeight+1,96,96,PixelFormats.Pbgra32);
                    bmp.Render(host);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
                    using (var file=File.Create(Path.Combine(Store.Root,lang+name+".png")))encoder.Save(file);
                }
                window.Close();
            }
            var popup=new PopupWindow();
            typeof(PopupWindow).GetField("_cat",priv).SetValue(popup,App.Store.Cats[1]);
            var search=(TextBox)typeof(PopupWindow).GetField("_search",priv).GetValue(popup);
            var list=(ListBox)typeof(PopupWindow).GetField("_list",priv).GetValue(popup);
            foreach (var query in new[]{"wei","weixin","wx","chat"})
            {
                search.Text=query;typeof(PopupWindow).GetMethod("Fill",priv).Invoke(popup,null);
                Expect(list.Items.Count>0 && list.SelectedIndex==0,"popup result "+query);
            }
            search.Clear();
            typeof(PopupWindow).GetMethod("ShowTargets",priv).Invoke(popup,null);
            var targets=(ScrollViewer)typeof(PopupWindow).GetField("_targets",priv).GetValue(popup);
            Expect(((StackPanel)targets.Content).Children.Count==App.Store.Cats.Count-1,"cross-folder drop targets");
            var stage=(Stage)popup.Content;
            Expect(!stage.HasBackdrop,"new popup starts without screen capture");
            typeof(PopupWindow).GetField("_hub",priv).SetValue(popup,true);
            typeof(PopupWindow).GetMethod("Fill",priv).Invoke(popup,null);
            var tabs=(System.Collections.IList)typeof(PopupWindow).GetField("_tabs",priv).GetValue(popup);
            var row=(Canvas)typeof(PopupWindow).GetField("_row",priv).GetValue(popup);
            Expect(tabs.Count==App.Store.Cats.Count && row.Children.Count==2*tabs.Count+1,"category row survives shared objects created on another thread");
            // 撤销会换成新的一份分类，窗口要停在同一个分类上，而且每个按钮都指向新的那份
            var here=App.Store.Cats[1]; typeof(PopupWindow).GetField("_cat",priv).SetValue(popup,here);
            var moved=App.Store.Cats.First(c=>c.Items.Count>0); App.Store.MoveTo(new[]{moved.Items[0]},App.Store.Cats.First(c=>c!=moved)); popup.Refresh();
            App.Store.Undo(); popup.Refresh();
            var cat=(Category)typeof(PopupWindow).GetField("_cat",priv).GetValue(popup);
            Expect(cat.Id==here.Id && App.Store.Cats.Contains(cat),"undo stays in the same category");
            tabs=(System.Collections.IList)typeof(PopupWindow).GetField("_tabs",priv).GetValue(popup);
            var held=tabs.Cast<object>().Select(t=>(Category)t.GetType().GetField("Cat").GetValue(t)).ToList();
            Expect(held.SequenceEqual(App.Store.Cats),"category row points at current data after undo");
            list=(ListBox)typeof(PopupWindow).GetField("_list",priv).GetValue(popup);
            Expect(list.Items.Cast<ListBoxItem>().Select(x=>(Item)x.Tag).SequenceEqual(cat.Items),"list shows current data after undo");
            app.Shutdown();
        }
    }
}
