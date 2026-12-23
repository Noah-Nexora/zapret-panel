using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;
using System.Management;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Linq;
class ZapPanel : Form {
 static string root=Application.StartupPath, bin=Path.Combine(root,"bin"), exe=Path.Combine(bin,"winws.exe");
 static string Profile(bool direct){return direct?"START-NO-VPN.bat":"START-UNIVERSAL.bat";}
 static string Args(bool direct){
   var lines=File.ReadAllLines(Path.Combine(root,Profile(direct)));
   string prefix="\"%BIN%winws.exe\" ";
   int i=Array.FindIndex(lines,x=>x.StartsWith(prefix));
   if(i<0) throw new Exception("Нет команды запуска в "+Profile(direct));
   string s=lines[i].Substring(prefix.Length);
   while(s.EndsWith("^")) s=s.TrimEnd('^')+lines[++i];
   s=s.Replace("%BIN%",bin+"\\").Replace("%LISTS%",Path.Combine(root,"lists")+"\\");
   if(!File.Exists(exe)||!s.StartsWith("--wf-tcp=")||s.Contains("%")) throw new Exception("Проверьте bin и "+Profile(direct));
   foreach(Match m in Regex.Matches(s,"\"([^\"]+)\"")) if(!File.Exists(m.Groups[1].Value))throw new Exception("Нет файла "+m.Groups[1].Value);
   return s;
 }
 static Color bg=Color.FromArgb(17,25,40), muted=Color.FromArgb(166,184,207), mint=Color.FromArgb(77,229,182), tile=Color.FromArgb(33,47,68), coral=Color.FromArgb(255,154,144);
 Label status,detail; Button power,restart; NotifyIcon tray; ToolStripItem toggle,again; bool quitting,busy;
 System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer();
 Button[] modes=new Button[3];
 Label hint;
 int selection=0,managed=0,changes=0;
 bool activeDirect,desired;
 static bool Happ(){
   try{return System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Any(n=>
     n.Name.Equals("happ-xray",StringComparison.OrdinalIgnoreCase) &&
     n.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up);}
   catch{return true;}
 }
 static bool Direct(int choice,bool happ){return choice==1 || (choice==0 && !happ);}
 void SelectMode(int choice){
   if(busy)return;
   selection=choice;changes=0;UpdateState();
   if(managed>0 && managed==Scan() && desired!=activeDirect)Run("restart");
 }
 Label Txt(string t,int x,int y,int w,int h,float size,Color color,bool bold){
   var l=new Label{Text=t,Bounds=new Rectangle(x,y,w,h),ForeColor=color,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft};
   Controls.Add(l);return l;
 }
 Button Btn(string t,int x,int y,int w,int h,Action a){
   var b=new Button{Text=t,Bounds=new Rectangle(x,y,w,h),FlatStyle=FlatStyle.Flat,BackColor=tile,ForeColor=Color.White,Cursor=Cursors.Hand,Font=new Font("Segoe UI",10,FontStyle.Bold)};
   b.FlatAppearance.BorderSize=0;b.Click+=(o,e)=>a();Controls.Add(b);return b;
 }
 void Reveal(){Show();WindowState=FormWindowState.Normal;Activate();}
 void Quit(){if(busy)return;quitting=true;Close();}
 public ZapPanel(bool test,EventWaitHandle signal){
   Text="Zapret  •  Управление";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);BackColor=bg;
   AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(420,418);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
   Txt("ZAPRET",24,15,155,32,15,Color.White,true);
   Txt("Профиль   /   Universal",176,16,220,32,10,muted,false).TextAlign=ContentAlignment.MiddleRight;
   status=Txt("",22,64,380,54,23,mint,true);
   detail=Txt("",25,119,373,35,10,muted,false);
   modes[0]=Btn("Авто",26,162,112,40,()=>SelectMode(0));
   modes[1]=Btn("Без VPN",146,162,120,40,()=>SelectMode(1));
   modes[2]=Btn("С Happ",274,162,120,40,()=>SelectMode(2));
   hint=Txt("",25,204,380,43,9,muted,false);
   power=Btn("",26,254,213,51,()=>Run("toggle"));
   restart=Btn("Перезапустить",249,254,145,51,()=>Run("restart"));
   Btn("Свернуть в трей",26,316,213,39,()=>Hide());
   Btn("Выход",249,316,145,39,Quit);
   Txt("Закрытие панели не останавливает Zapret.",25,365,375,33,9,muted,false);
   var menu=new ContextMenuStrip();
   menu.Items.Add("Открыть панель",null,(o,e)=>Reveal());
   toggle=menu.Items.Add("",null,(o,e)=>Run("toggle"));
   again=menu.Items.Add("Перезапустить",null,(o,e)=>Run("restart"));
   menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add("Закрыть панель",null,(o,e)=>Quit());
   tray=new NotifyIcon{Icon=Icon,ContextMenuStrip=menu,Visible=!test};
   tray.MouseClick+=(o,e)=>{if(e.Button==MouseButtons.Left)Reveal();};
   Resize+=(o,e)=>{if(WindowState==FormWindowState.Minimized)Hide();};
   FormClosing+=(o,e)=>{if(!quitting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
   FormClosed+=(o,e)=>{clock.Stop();tray.Dispose();};
   clock.Interval=900;clock.Tick+=(o,e)=>{if(signal.WaitOne(0))Reveal();UpdateState();};
   UpdateState();if(!test)clock.Start();
 }
 int Scan(){
   int id=0;
   foreach(var p in Process.GetProcessesByName("winws"))using(p){
     try{if(id!=0||!String.Equals(p.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase))return -1;id=p.Id;}
     catch{return -1;}
   }
   return id;
 }
 void UpdateState(){
   if(busy)return;
   int id=Scan();bool on=id>0;
   status.Text=id<0?"Другой экземпляр":on?"Включён":"Выключен";
   status.ForeColor=on?mint:Color.White;
   bool happ=Happ();
   desired=Direct(selection,happ);
   if(id!=managed)managed=0;
   for(int k=0;k<3;k++){
     modes[k].BackColor=k==selection?Color.FromArgb(43,83,90):tile;
     modes[k].ForeColor=k==selection?mint:Color.White;
   }
   string profile=desired?"Без VPN":"С Happ";
   detail.Text=id<0?"Закройте другой Zapret перед запуском.":on&&managed==0?"Для смены профиля нажмите «Перезапустить»":profile+"   /   "+(happ?"Туннель Happ активен":"Туннель Happ не найден");
   hint.Text=selection==0?"Автовыбор по состоянию туннеля Happ.":desired?(happ?"Отключите Happ для работы без VPN.":"Используйте обычный ярлык Discord."):"Discord работает через Happ. Включите VPN.";
   tray.Text="Zapret  •  "+status.Text+"  •  "+profile;
   power.Text=toggle.Text=on?"Выключить":"Включить";
   power.BackColor=on?coral:mint;power.ForeColor=bg;
   power.Enabled=toggle.Enabled=id>=0;restart.Enabled=again.Enabled=on;
   if(on && managed==id && desired!=activeDirect && selection==0){
     detail.Text="Ожидание переключения профиля…";
     if(++changes>=4){changes=0;Run("restart");}
   }else changes=0;
 }
 async void Run(string mode){
   if(busy)return;
   busy=true;power.Enabled=restart.Enabled=toggle.Enabled=again.Enabled=false;
   try{
     int id=Scan();if(id<0 || (id>0)!=(power.Text=="Выключить"))return;
     bool direct=Direct(selection,Happ());
     string args=id==0||mode=="restart"?Args(direct):null;
     if(id>0){
       using(var q=new ManagementObjectSearcher("SELECT Name FROM Win32_Service WHERE ProcessId="+id))
       using(var services=q.Get())if(services.Count>0)throw new Exception("Zapret запущен службой. Используйте service.bat.");
       using(var p=Process.GetProcessById(id)){
         if(!String.Equals(p.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase))return;
         p.Kill();if(!p.WaitForExit(3000))throw new Exception("Процесс не завершился.");
       }
     }
     if(args!=null){
       status.Text="Запуск…";detail.Text="Проверка процесса winws.exe";
       await System.Threading.Tasks.Task.Delay(350);
       if(Scan()!=0)throw new Exception("Уже запущен другой экземпляр.");
       using(var p=Process.Start(new ProcessStartInfo(exe,args){WorkingDirectory=bin,UseShellExecute=false,CreateNoWindow=true})){
         await System.Threading.Tasks.Task.Delay(1200);
         if(p.HasExited)throw new Exception("Ошибка запуска, код "+p.ExitCode+". Для диагностики откройте "+Profile(direct));
         managed=p.Id;activeDirect=direct;
       }
     }
   }catch(Exception e){managed=0;MessageBox.Show(e.Message,"Zapret",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
   finally{busy=false;if(!IsDisposed)UpdateState();}
 }
 [STAThread] static void Main(string[] a){
   Application.EnableVisualStyles();
   bool first;
   using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\ZapretUniversalPanel2026",out first)){
     if(!first){signal.Set();return;}
     bool test=a.Length==1&&a[0]=="--test";
     using(var f=new ZapPanel(test,signal)){
       if(test){
         if(Direct(0,true)||!Direct(0,false)||!Direct(1,true)||Direct(2,false))throw new Exception("Mode");
         foreach(bool d in new[]{true,false}){
           string args=Args(d);
           if(args.Split(new[]{"--new"},StringSplitOptions.None).Length!=(d?13:10)||!args.Contains("list-epic.txt")||args.Contains("--filter-l7=discord")!=d||args.Contains("--wf-iface=")==d)throw new Exception("Profile");
         }
         f.Opacity=0;f.Show();Application.DoEvents();
         foreach(int k in new[]{1,2,0}){f.modes[k].PerformClick();if(f.selection!=k)throw new Exception("Mode button");}
         if(f.tray.ContextMenuStrip.Items.Count!=5 || f.power.Text.Length==0)throw new Exception("Menu");
         using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,f.Width,f.Height));b.Save(Path.Combine(root,"utils","panel","preview.png"));}return;}
       Application.Run(f);
     }
   }
 }
}



