using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal sealed class SetupForm : Form
{
    private readonly string installPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Pulse Clicker");
    private readonly CheckBox desktopShortcut = new CheckBox();
    private readonly Button installButton = new Button();
    private readonly Button uninstallButton = new Button();
    private readonly CheckBox removeData = new CheckBox();
    private static readonly string[] preferences={"macros.xml","autoclicker-settings.txt","interface.txt"};
    private readonly Label message = new Label();
    public SetupForm() {
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); Text="Pulse Clicker • Instalação"; StartPosition=FormStartPosition.CenterScreen; ClientSize=new Size(460,366); FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false;
        BackColor=Color.FromArgb(17,15,24); ForeColor=Color.FromArgb(239,235,247); Font=new Font("Segoe UI",9);
        Label title=new Label(); title.Text="Pulse Clicker"; title.Location=new Point(24,22); title.Size=new Size(410,34); title.Font=new Font("Segoe UI Semibold",19); title.ForeColor=Color.FromArgb(242,233,255); Controls.Add(title);
        Label subtitle=new Label(); subtitle.Text="Instala o app no seu perfil do Windows."; subtitle.Location=new Point(26,62); subtitle.Size=new Size(410,24); subtitle.ForeColor=Color.FromArgb(172,161,190); Controls.Add(subtitle);
        Label pathTitle=new Label(); pathTitle.Text="Pasta de instalação"; pathTitle.Location=new Point(26,111); pathTitle.Size=new Size(410,22); pathTitle.ForeColor=Color.FromArgb(190,137,255); Controls.Add(pathTitle);
        Label path=new Label(); path.Text=installPath; path.Location=new Point(26,137); path.Size=new Size(408,42); path.ForeColor=Color.FromArgb(224,218,237); Controls.Add(path);
        desktopShortcut.Text="Criar atalho na área de trabalho"; desktopShortcut.Checked=true; desktopShortcut.Location=new Point(26,194); desktopShortcut.Size=new Size(350,26); desktopShortcut.ForeColor=Color.FromArgb(224,218,237); Controls.Add(desktopShortcut);
        installButton.Text="Instalar"; installButton.Location=new Point(26,232); installButton.Size=new Size(160,42); installButton.BackColor=Color.FromArgb(139,82,222); installButton.ForeColor=Color.White; installButton.FlatStyle=FlatStyle.Flat; installButton.FlatAppearance.BorderSize=0; installButton.Font=new Font("Segoe UI Semibold",10); Controls.Add(installButton);
        removeData.Text="Apagar macros e preferências ao desinstalar";
        removeData.SetBounds(26,211,408,26); removeData.ForeColor=Color.FromArgb(255,176,193);
        Controls.Add(removeData);
        desktopShortcut.Top=181;
        installButton.SetBounds(26,251,198,42);
        uninstallButton.Text="Desinstalar";
        uninstallButton.SetBounds(236,251,198,42);
        uninstallButton.BackColor=Color.FromArgb(67,35,53);
        uninstallButton.ForeColor=Color.FromArgb(255,190,203);
        uninstallButton.Font=installButton.Font;
        uninstallButton.FlatStyle=FlatStyle.Flat;
        uninstallButton.FlatAppearance.BorderSize=0;
        Controls.Add(uninstallButton);
        message.SetBounds(26,306,408,48); message.ForeColor=Color.FromArgb(190,181,207); Controls.Add(message);
        installButton.Click += Install;
        uninstallButton.Click += Uninstall;
        RefreshActions();
    }
    private void RefreshActions() {
        bool installed=File.Exists(Path.Combine(installPath,"PulseClicker.exe"));
        installButton.Text=installed?"Reinstalar":"Instalar";
        uninstallButton.Enabled=removeData.Enabled=installed;
        removeData.Checked=false;
        message.Text=installed?"Ao desinstalar, você mantém seus dados por padrão.":"Pronto para instalar.";
    }
    private void Uninstall(object sender,EventArgs e) {
        bool erase=removeData.Checked;
        string prompt=erase?"Desinstalar o Pulse Clicker e apagar permanentemente as macros e preferências desta instalação?":
            "Desinstalar o Pulse Clicker e remover seus atalhos? As macros e preferências serão mantidas.";
        if(MessageBox.Show(this,prompt,"Desinstalar Pulse Clicker",MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        try {
            UninstallFiles(installPath,Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),erase);
            RefreshActions();
            message.Text=erase?"Pulse Clicker e dados removidos.":"Desinstalado. Macros e preferências mantidas.";
        } catch(Exception ex) {
            MessageBox.Show(this,"Feche o Pulse Clicker e tente novamente.\n"+ex.Message,
                "Desinstalação incompleta",MessageBoxButtons.OK,MessageBoxIcon.Error);
        }
    }
    private static void RemoveShortcut(string path,string target) {
        if(!File.Exists(path))return;
        Type shellType=Type.GetTypeFromProgID("WScript.Shell");
        object shell=Activator.CreateInstance(shellType);
        object link=shellType.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{path});
        string actual=(string)link.GetType().InvokeMember("TargetPath",BindingFlags.GetProperty,null,link,null);
        if(string.Equals(actual,target,StringComparison.OrdinalIgnoreCase))File.Delete(path);
    }
    private static void RemoveEmptyFolder(string path) {
        if(Directory.Exists(path) && Directory.GetFileSystemEntries(path).Length==0)Directory.Delete(path,false);
    }
    private static void UninstallFiles(string folder,string programs,string desktop,bool erase) {
        string exe=Path.Combine(folder,"PulseClicker.exe");
        if(!File.Exists(exe))throw new FileNotFoundException("Instalação não encontrada.");
        if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("A pasta de instalação é um link.");
        File.Delete(exe);
        if(!string.IsNullOrEmpty(programs)){
            string menu=Path.Combine(programs,"Pulse Clicker");
            RemoveShortcut(Path.Combine(menu,"Pulse Clicker.lnk"),exe);
            RemoveEmptyFolder(menu);
        }
        if(!string.IsNullOrEmpty(desktop))RemoveShortcut(Path.Combine(desktop,"Pulse Clicker.lnk"),exe);
        if(erase)foreach(string file in preferences)File.Delete(Path.Combine(folder,file));
        RemoveEmptyFolder(folder);
    }
    private void Install(object sender,EventArgs e) {
        try {
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            InstallFiles(installPath,Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                desktopShortcut.Checked ? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) : null,
                Path.Combine(local,"Programs","Auto Clicker"));
            RefreshActions();
            message.Text="Instalado. Atalho criado no menu Iniciar."; message.ForeColor=Color.FromArgb(172,226,187);
        } catch(Exception ex) { MessageBox.Show(ex.Message,"Falha na instalação",MessageBoxButtons.OK,MessageBoxIcon.Error); }
    }
    private static void InstallFiles(string installPath,string programs,string desktop,string previous) {
            Directory.CreateDirectory(installPath); string installedExe=Path.Combine(installPath,"PulseClicker.exe");
            using(Stream payload=Assembly.GetExecutingAssembly().GetManifestResourceStream("PulseClickerPayload.exe")) {
                if(payload==null) throw new InvalidOperationException("O Pulse Clicker não está incluído neste instalador.");
                using(FileStream destination=new FileStream(installedExe,FileMode.Create,FileAccess.Write,FileShare.None)) payload.CopyTo(destination);
            }
            foreach(string file in preferences) {
                string source=Path.Combine(previous,file), target=Path.Combine(installPath,file);
                if(File.Exists(source) && !File.Exists(target)) File.Copy(source,target);
            }
            string menuFolder=Path.Combine(programs,"Pulse Clicker"); Directory.CreateDirectory(menuFolder);
            CreateShortcut(Path.Combine(menuFolder,"Pulse Clicker.lnk"),installedExe);
            if(desktop!=null) CreateShortcut(Path.Combine(desktop,"Pulse Clicker.lnk"),installedExe);
    }
    private static void CreateShortcut(string path,string target) {
        Type shellType=Type.GetTypeFromProgID("WScript.Shell"); if(shellType==null) throw new InvalidOperationException("O Windows Script Host não está disponível para criar atalhos.");
        object shell=Activator.CreateInstance(shellType); object shortcut=shellType.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{path}); Type shortcutType=shortcut.GetType();
        shortcutType.InvokeMember("TargetPath",BindingFlags.SetProperty,null,shortcut,new object[]{target});
        shortcutType.InvokeMember("WorkingDirectory",BindingFlags.SetProperty,null,shortcut,new object[]{Path.GetDirectoryName(target)});
        shortcutType.InvokeMember("IconLocation",BindingFlags.SetProperty,null,shortcut,new object[]{target+",0"});
        shortcutType.InvokeMember("Description",BindingFlags.SetProperty,null,shortcut,new object[]{"Pulse Clicker"});
        shortcutType.InvokeMember("Save",BindingFlags.InvokeMethod,null,shortcut,null);
    }
    [STAThread] private static void Main() { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new SetupForm()); }
}
