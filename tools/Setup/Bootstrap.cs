using Sakura.Application;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;

static class Bootstrap
{
    [STAThread]
    static int Main(string[] args)
    {
        var path = Path.Combine(Path.GetTempPath(),"Sakura-"+Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(path);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Sakura.zip"))
            using (var zip = new ZipArchive(stream,ZipArchiveMode.Read))
            {
                foreach (var entry in zip.Entries)
                {
                    if (entry.Name != entry.FullName || entry.Name.Contains(":") || entry.Name.Contains("\\"))
                        throw new InvalidDataException(Ui.Package);
                    entry.ExtractToFile(Path.Combine(path,entry.Name));
                }
            }
            bool testing = args.Length==1 && args[0]=="--check";
            var start = new ProcessStartInfo(Path.Combine(path,"Sakura.Studio.exe"),testing?"--check":"--setup")
                { WorkingDirectory=path, UseShellExecute=false };
            using (var child=Process.Start(start))
            {
                child.WaitForExit();
                return child.ExitCode;
            }
        }
        catch(Exception e)
        {
            if (args.Length==0) MessageBox.Show(e.Message,"Sakura",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        }
        finally
        {
            try { if (Directory.Exists(path)) Directory.Delete(path,true); }
            catch(IOException) { }
            catch(UnauthorizedAccessException) { }
        }
    }
}
