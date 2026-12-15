using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace WinPulseDesktop
{
    public class HealthRow { public string title {get;set;} public string status {get;set;} public string detail {get;set;} public string next {get;set;} }
    public class HealthReport {
        public int schemaVersion {get;set;} public string view {get;set;} public string generatedAt {get;set;}
        public Dictionary<string,string> facts {get;set;} public HealthRow[] rows {get;set;} public string[] readErrors {get;set;}
    }
    sealed partial class Shell
    {
        HealthReport machineFacts;
        async Task<HealthReport> ReadHealth(string view)
        {
            if(!new[]{"Facts","Drivers","Stability","Power","Network","Storage"}.Contains(view))throw new ArgumentException("Неизвестная проверка.");
            if(offline)return new HealthReport{schemaVersion=1,view=view,facts=new Dictionary<string,string>(),rows=new HealthRow[0],readErrors=new[]{"Просмотр интерфейса. Данные ПК не запрашивались."}};
            var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
                "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \""+Path.Combine(Root,@"Main\HealthData.ps1")+"\" -View "+view){
                WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            using(var p=new Process{StartInfo=start}){
                p.Start();reader=p;
                try {
                    var output=p.StandardOutput.ReadToEndAsync();var error=p.StandardError.ReadToEndAsync();
                    var completion=Task.Run(()=>p.WaitForExit());
                    if(await Task.WhenAny(completion,Task.Delay(90000))!=completion){try{p.Kill();}catch(InvalidOperationException){}throw new IOException("Проверка превысила 90 секунд. Попробуй еще раз.");}
                    await Task.WhenAll(output,error,completion);
                    if(p.ExitCode!=0)throw new IOException(error.Result.Trim().Length>0?error.Result.Trim():"Источник вернул код "+p.ExitCode);
                    var data=json.Deserialize<HealthReport>(output.Result);
                    if(data==null || data.schemaVersion!=1 || data.view!=view || data.rows==null || data.facts==null || data.readErrors==null)throw new InvalidDataException("Источник вернул неполный отчет.");
                    return data;
                }finally{if(reader==p)reader=null;}
            }
        }
        async void HealthPage(StackPanel panel,string target)
        {
            int request=generation;
            string view=target=="DRIVERS"?"Drivers":target=="STABILITY"?"Stability":target=="POWERREPORT"?"Power":target=="NETWORK"?"Network":"Storage";
            string scope=target=="DRIVERS"?"Проверяем подключенные устройства, коды PnP, версии и сведения WMI о подписи. Это помогает найти явные ошибки, но не обнаруживает все конфликты и не доказывает исправность драйвера.":
                target=="NETWORK"?"Читаем сетевые параметры и отправляем 4 ICMP-запроса на 1.1.1.1. Проверка не меняет DNS и настройки адаптеров.":
                target=="STABILITY"?"Читаем ошибки и критические события за 7 дней, до 60 из каждого журнала. Одна запись не устанавливает причину сбоя.":
                target=="POWERREPORT"?"Смотрим батарею и активную схему. Оценка емкости зависит от данных контроллера.":"Показываем свободное место. Очистка запускается отдельно, после выбора и проверки блоков.";
            panel.Children.Add(Card(Text("Что проверяем",20,true),Text(scope),Text("Настройки системы не изменяются. Права администратора для этой страницы не запрашиваются.",13)));
            var state=Text("Чтение источников…",15);panel.Children.Add(state);
            var filter=new TextBox{Margin=new Thickness(0,4,8,8)};AutomationProperties.SetName(filter,"Поиск по отчету");
            var onlyProblems=new CheckBox{Content=Text("Только ошибки и неполные данные",14),Margin=new Thickness(0,5,0,8)};
            panel.Children.Add(Text("Поиск по устройству, коду или тексту",13));panel.Children.Add(filter);
            if(target=="DRIVERS")panel.Children.Add(onlyProblems);
            var rows=new StackPanel();panel.Children.Add(rows);
            try {
                HealthReport data=await ReadHealth(view);if(request!=generation)return;
                state.Text="Проверка: "+(data.generatedAt??"режим просмотра")+"   ·   Записей: "+data.rows.Length;
                if(target=="DRIVERS")state.Text+="   ·   Ошибок устройств: "+Value(data.facts,"problemCount");
                if(data.readErrors.Length>0)panel.Children.Insert(panel.Children.IndexOf(rows),Card(Text("Данные получены частично",17,true),Text(String.Join("\n",data.readErrors),14),Text("Недоступный источник не считается исправным. Можно повторить проверку или открыть штатную панель Windows.",13)));
                Action render=delegate {
                    rows.Children.Clear();
                    foreach(var r in data.rows.Where(r=>Match(r.title+" "+r.status+" "+r.detail,filter.Text.Trim()) && (target!="DRIVERS" || onlyProblems.IsChecked!=true || r.status!="Работает"))){
                        var details=new StackPanel();details.Children.Add(Text(r.detail,14));details.Children.Add(Text("Что делать дальше",14,true));details.Children.Add(Text(r.next,14));
                        rows.Children.Add(Card(Text(r.title,17,true),Badge(r.status),new Expander{Header=Text("Подробности и следующий шаг",14),Content=details,Foreground=Color("#DFE2EE")}));
                    }
                    if(rows.Children.Count==0)rows.Children.Add(Card(Text(data.rows.Length==0?"Нет доступных записей":"Совпадений нет",18,true),Text(data.rows.Length==0?"Смотри состояние источников выше. Пустой отчет не подтверждает отсутствие неисправностей.":"Измени поиск или фильтр.")));
                };
                filter.TextChanged+=delegate{render();};onlyProblems.Click+=delegate{render();};render();
                panel.Children.Add(Flow(Button("Повторить проверку",()=>OpenTool(target,target=="POWERREPORT" || target=="STORAGE"?Pages[9]:Pages[7])),
                    Button("Сохранить отчет…",()=>ExportHealth(data)),Button(target=="DRIVERS"?"Диспетчер устройств":"Панели Windows",()=>{if(target=="DRIVERS")Open("devmgmt.msc");else OpenTool("PANELS",Pages[9]);})));
            }catch(Exception e){if(request==generation){state.Text="Проверка не завершена. "+e.Message;panel.Children.Add(Button("Повторить",()=>OpenTool(target,target=="POWERREPORT" || target=="STORAGE"?Pages[9]:Pages[7])));}}
        }
        void ExportHealth(HealthReport data)
        {
            if(offline)return;
            var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Текстовый отчет|*.txt",FileName="WinPulse-"+data.view+"-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".txt"};
            if(dialog.ShowDialog(window)!=true)return;
            string text="WinPulse 7.13.1 | "+data.view+" | "+data.generatedAt+Environment.NewLine+
                String.Join(Environment.NewLine+Environment.NewLine,data.rows.Select(r=>r.title+" | "+r.status+Environment.NewLine+r.detail+Environment.NewLine+"Далее: "+r.next));
            if(data.readErrors.Length>0)text+=Environment.NewLine+"Недоступные источники: "+String.Join("; ",data.readErrors);
            File.WriteAllText(dialog.FileName,text,new UTF8Encoding(true));
        }
    }
}
// END OF FILE | Всего твиков в файле: 0
