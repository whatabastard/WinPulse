using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace WinPulseDesktop
{
    public class SelectedProfile { public int schemaVersion {get;set;} public string[] blocks {get;set;} public string visual {get;set;} }
    sealed partial class Shell
    {
        readonly HashSet<string> selection=new HashSet<string>(StringComparer.Ordinal);
        string selectedVisual="Keep",checkedSelection,selectionMessage;
        static WrapPanel Flow(params UIElement[] items){var row=new WrapPanel();foreach(var item in items)row.Children.Add(item);return row;}
        static string RiskName(int n){return new[]{"","Низкий риск","Средний риск","Высокий риск","Критический риск"}[Math.Max(1,Math.Min(4,n))];}
        static string RiskColor(int n){return n>=4?"#F58B94":n==3?"#E8B085":n==2?"#E2CD8C":"#9DD8C3";}
        static string Friendly(Block b){return String.IsNullOrEmpty(b.friendlyTitle)?b.title:b.friendlyTitle;}
        string SelectionPath {get{return Path.Combine(Root,".selected_profile.json");}}
        SelectedProfile ValidateProfile(SelectedProfile data)
        {
            if(data==null || data.schemaVersion!=1 || data.blocks==null || data.blocks.Length>catalog.blocks.Length || !Visuals.Contains(data.visual))throw new InvalidDataException("Неподдерживаемый профиль. Нужен JSON WinPulse с версией схемы 1.");
            var ids=new HashSet<string>(catalog.blocks.Select(b=>b.id),StringComparer.Ordinal);
            if(data.blocks.Any(id=>id==null || !ids.Contains(id)) || data.blocks.Distinct(StringComparer.Ordinal).Count()!=data.blocks.Length)throw new InvalidDataException("В профиле есть неизвестные или повторяющиеся блоки. Импорт отменен.");
            return data;
        }
        SelectedProfile ReadProfile(string path)
        {
            if(new FileInfo(path).Length>65536)throw new InvalidDataException("Профиль слишком большой, допустимо до 64 КБ.");
            return ValidateProfile(json.Deserialize<SelectedProfile>(File.ReadAllText(path,Encoding.UTF8)));
        }
        void LoadSelection()
        {
            if(offline || !File.Exists(SelectionPath))return;
            try{var data=ReadProfile(SelectionPath);selection.UnionWith(data.blocks);selectedVisual=data.visual;}
            catch(Exception e){selectionMessage="Сохраненный набор не загружен. "+e.Message;}
        }
        SelectedProfile CurrentProfile(){return new SelectedProfile{schemaVersion=1,blocks=selection.OrderBy(s=>s,StringComparer.Ordinal).ToArray(),visual=selectedVisual};}
        void SaveSelection()
        {
            checkedSelection=null;
            if(offline)return;
            string temp=SelectionPath+".tmp";
            try{File.WriteAllText(temp,json.Serialize(CurrentProfile()),new UTF8Encoding(false));if(File.Exists(SelectionPath))File.Replace(temp,SelectionPath,null);else File.Move(temp,SelectionPath);selectionMessage=null;}
            catch(Exception e){selectionMessage="Набор сохранен только до закрытия окна. "+e.Message;try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}}
        }
        string Fingerprint()
        {
            var text=new StringBuilder(json.Serialize(CurrentProfile()));
            foreach(string path in new[]{"winpulse.bat",@"Main\Help\catalog.json"}.Concat(Directory.GetFiles(Path.Combine(Root,"lib"),"*.*").Select(Path.GetFullPath))){
                string full=Path.IsPathRooted(path)?path:Path.Combine(Root,path);var info=new FileInfo(full);
                text.Append('|').Append(info.FullName).Append('|').Append(info.Length).Append('|').Append(info.LastWriteTimeUtc.Ticks);
            }
            using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())));
        }
        string SelectionArguments(){return String.Join(",",selection.OrderBy(s=>s,StringComparer.Ordinal).Select(s=>s.Substring(1)));}
        bool ValidSelectionArguments(string value)
        {
            if(String.IsNullOrEmpty(value) || value.Length>206 || !Regex.IsMatch(value,@"^[0-9]{2}(,[0-9]{2})*$"))return false;
            string[] ids=value.Split(',');return ids.Length==ids.Distinct().Count() && ids.All(id=>catalog.blocks.Any(b=>b.id=="B"+id));
        }
        string Recommendation(Block b)
        {
            if(machineFacts==null)return "Рекомендация пока не рассчитана. Нажми «Проверить мой ПК».";
            var f=machineFacts.facts;
            if(b.risk>=4)return "Не рекомендуется для первого запуска: меняет защиту, загрузку или критические параметры. Нужна конкретная причина и отдельный замер.";
            if(b.category=="exp")return "Только при воспроизводимой проблеме и отдельной проверке. Экспериментальный блок не становится полезнее от количества выбранных твиков.";
            if(b.id=="B12" && Value(f,"animations")=="1")return "Рекомендуется рассмотреть MotionOnly на твоем ПК: анимация окон включена. Это меняет ощущение отклика, а не вычислительную мощность.";
            if(b.id=="B69" && new[]{"1","2","3","99"}.Contains(Value(f,"doMode")))return "Рекомендуется рассмотреть: обнаружена раздача обновлений другим ПК. Отключение может уменьшить фоновую отдачу. В локальной сети раздача бывает полезна.";
            if(b.id=="B69" && Value(f,"doMode")=="0")return "Уже соответствует: раздача обновлений другим ПК отключена. Повторное применение не требуется.";
            if(b.id=="B23" && Value(f,"laptop")=="1")return "Рекомендуется оставить гибернацию на твоем ПК: обнаружен ноутбук или батарея. Отключение уберет этот способ сохранения работы и быстрый запуск.";
            if(b.id=="B23" && Value(f,"hibernate")=="0")return "Уже соответствует: гибернация отключена. Не применяй ради повторения того же состояния.";
            if(b.id=="B60" && Value(f,"laptop")=="1")return "Рекомендуется сохранить сбалансированное питание: обнаружен ноутбук. Ultimate может увеличить расход батареи, нагрев и шум.";
            if(b.id=="B13" && Value(f,"gameDvr")=="1")return "Можно рассмотреть, если не записываешь игры: Game DVR включен. Сам факт включения не доказывает фоновую нагрузку.";
            if(b.id=="B61" && Value(f,"smb1")=="0")return "Уже соответствует: старый SMB1 отключен для сервера и клиента по прочитанным параметрам.";
            if(b.id=="B63" && Number(f,"startupCount")>6)return "Рекомендуется проверить список: найдено записей автозагрузки "+Number(f,"startupCount")+". Наличие записи еще не подтверждает запуск, отключай только знакомые приложения.";
            if(new[]{"B16","B64","B65"}.Contains(b.id)){
                double free;if(Double.TryParse(Value(f,"freeGb"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out free) && free<20)
                    return "Рекомендуется сначала проверить место: на системном диске "+free.ToString("0.#")+" ГБ свободно. Начни с просмотра файлов. Глубокая очистка может удалить возможность возврата обновлений.";
            }
            if(b.risk==3)return "Нужна твоя задача: высокий риск. По обнаруженному оборудованию рекомендовать этот блок всем нельзя.";
            return "По данным ПК однозначной рекомендации нет. Решение зависит от задачи и функций, которыми ты пользуешься. Применимость проверят защитные проверки.";
        }
        UIElement Guidance(Block b)
        {
            var panel=new StackPanel();
            var risk=Text(RiskName(b.risk)+(b.category=="exp"?"   ·   Эксперимент":"")+(b.irreversible?"   ·   Частично необратимо":""),13,true);risk.Foreground=Color(RiskColor(b.risk));panel.Children.Add(risk);
            panel.Children.Add(Text("Что даст",15,true));panel.Children.Add(Text(b.benefit,14));
            panel.Children.Add(Text("На твоем компьютере",15,true));panel.Children.Add(Text(Recommendation(b),14));
            panel.Children.Add(Text("До применения",15,true));panel.Children.Add(Text(b.before,14));
            panel.Children.Add(Text("После применения",15,true));panel.Children.Add(Text(b.after,14));
            panel.Children.Add(Text("Как вернуть",15,true));panel.Children.Add(Text(b.rollback,14));
            var technical=new StackPanel();technical.Children.Add(Text(b.context,13));
            foreach(var op in b.operations)technical.Children.Add(Text(op.id.ToString("000")+"   "+op.description+"\n"+op.help,13));
            panel.Children.Add(new Expander{Header=Text("Технический состав: "+b.operations.Length+" операций каталога",14),Content=technical,Foreground=Color("#DCE1F0")});
            return panel;
        }
        static Expander RiskLegend()
        {
            return new Expander{Header=Text("Что означают уровни риска",14),Foreground=Color("#D9DEEB"),Content=Text("Низкий: в основном оформление и удобство, последствия обычно легко заметить и вернуть.\nСредний: меняет работу функций Windows, сначала проверь, пользуешься ли ими.\nВысокий: может нарушить работу служб, приложений или устройств, отдельные действия необратимы.\nКритический: затрагивает защиту, загрузку или глубокое удаление. Нужны конкретная цель и готовность к восстановлению.\nЭксперимент и необратимость отмечаются отдельно. Риск не равен рекомендации. Защитные проверки проверяют применимость, но не гарантируют отсутствие проблем.",14)};
        }
        void ShowTweaks(StackPanel panel)
        {
            int request=generation;
            var state=Text(selectionMessage??"Рекомендации не заменяют проверку движка. Ничего не выбирается автоматически.",13);
            TextBlock count,high,permanent;
            var summary=Row(Kpi("Выбрано",out count),Kpi("Высокий риск*",out high,"#E8B085"),Kpi("Необратимые",out permanent,"#F58B94"));
            summary.ToolTip="Высокий риск включает высокий и критический. Необратимость означает, что часть действий нельзя полностью вернуть.";
            var planState=Text("",12);
            var query=new TextBox{Text=quickSearch,Margin=new Thickness(0,0,0,8),ToolTip="Ищи по названию, коду или задаче."};tweakSearch=query;AutomationProperties.SetName(query,"Поиск выборочных твиков");
            var topic=Picker("Раздел",new[]{"Все разделы"}.Concat(catalog.blocks.Select(b=>b.topic).Distinct().OrderBy(t=>t)).ToArray(),0);
            var risk=Picker("Уровень риска",new[]{"Все уровни риска","Низкий риск","Средний риск","Высокий риск","Критический риск"},0);
            var selectedOnly=new CheckBox{Content=Text("Только выбранные",14),Margin=new Thickness(0,5,12,8)};
            var style=Picker("Оформление набора",VisualLabels,Array.IndexOf(Visuals,selectedVisual));
            var list=new StackPanel();Action render=null,update=null;
            var apply=Button("Применить...",async delegate {
                if(offline)return;
                if(checkedSelection!=Fingerprint()){state.Text="Набор изменился. Сначала повтори предпросмотр.";update();return;}
                int critical=catalog.blocks.Count(b=>selection.Contains(b.id) && b.risk>=3);
                if(MessageBox.Show(window,"Будут применены выбранные блоки: "+selection.Count+". Высокий или критический риск: "+critical+".\nСохрани работу и резервную копию важных файлов. Точка восстановления не заменяет ее.\nПродолжить к проверкам и подтверждениям движка?","WinPulse | Применение",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                checkedSelection=null;await ExecuteSession("CONSTRUCTOR","live",selectedVisual,SelectionArguments());if(request==generation){state.Text="Открой итог и журнал сессии. Перезагрузи ПК, если движок просит, и повтори тот же сценарий проверки.";update();}
            },true);
            var preview=Button("Предпросмотр",async delegate {
                if(offline)return;
                string stamp=Fingerprint();checkedSelection=null;
                bool success=await ExecuteSession("CONSTRUCTOR","plan",selectedVisual,SelectionArguments());
                if(success && stamp==Fingerprint())checkedSelection=stamp;
                if(request==generation){state.Text=success?"Предпросмотр завершен. Изучи пропуски и ответы защитных проверок в журнале. При применении проверки повторятся.":"Предпросмотр не подтвержден. Смотри причины в журнале, повтори после исправления или изменения набора.";update();}
            });
            update=delegate {
                var blocks=catalog.blocks.Where(b=>selection.Contains(b.id)).ToArray();
                count.Text=blocks.Length.ToString();high.Text=blocks.Count(b=>b.risk>=3).ToString();permanent.Text=blocks.Count(b=>b.irreversible).ToString();
                bool conflict=selection.Contains("B44") && selection.Contains("B53");
                planState.Text=conflict?"Конфликт: Enhanced и Legacy TSC нельзя выбрать вместе.":checkedSelection!=null && checkedSelection==Fingerprint()?"Набор проверен в этой сессии окна. Пропущенные операции не считаются примененными.":"После любого изменения выбора или оформления нужен новый предпросмотр.";
                preview.IsEnabled=blocks.Length>0 && !conflict;apply.IsEnabled=blocks.Length>0 && !conflict && checkedSelection!=null && checkedSelection==Fingerprint();
                if(selectionMessage!=null)state.Text=selectionMessage;
            };
            render=delegate {
                list.Children.Clear();string term=query.Text.Trim();
                foreach(Block b in catalog.blocks.Where(b=>(topic.SelectedIndex==0 || b.topic==(string)topic.SelectedItem) && (risk.SelectedIndex==0 || b.risk==risk.SelectedIndex) && (selectedOnly.IsChecked!=true || selection.Contains(b.id)) && Match(b.id+" "+Friendly(b)+" "+b.title+" "+b.benefit+" "+b.topic,term))){
                    var check=new CheckBox{IsChecked=selection.Contains(b.id),VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(8,0,0,0)};
                    AutomationProperties.SetName(check,b.id+" "+Friendly(b)+". Включить в набор");
                    check.ToolTip="Включить в набор. Сам переключатель не применяет изменения.";
                    check.Click+=delegate{if(check.IsChecked==true)selection.Add(b.id);else selection.Remove(b.id);SaveSelection();update();if(selectedOnly.IsChecked==true)render();};
                    var title=Text(Friendly(b),15,true);title.Margin=new Thickness(0,0,0,8);
                    var code=Pill(b.id,Accent);((TextBlock)code.Child).FontFamily=new FontFamily("Consolas");code.VerticalAlignment=VerticalAlignment.Top;
                    var heading=new DockPanel();DockPanel.SetDock(code,Dock.Left);heading.Children.Add(code);heading.Children.Add(title);
                    var description=Text(b.benefit,13);description.TextWrapping=TextWrapping.NoWrap;description.TextTrimming=TextTrimming.CharacterEllipsis;description.ToolTip=b.benefit;
                    var detail=new Expander{Header=Text("Что изменится и откат",12),Foreground=Color(Accent)};
                    detail.Expanded+=delegate{if(detail.Content==null)detail.Content=Guidance(b);};
                    var info=new StackPanel();info.Children.Add(heading);info.Children.Add(description);info.Children.Add(detail);
                    string reason=Recommendation(b);
                    string status=machineFacts==null?"Не проверено":reason.StartsWith("Рекомендуется рассмотреть",StringComparison.Ordinal)?"Рекомендуется":reason.StartsWith("Уже соответствует",StringComparison.Ordinal)?"Уже настроено":reason.StartsWith("Не рекомендуется",StringComparison.Ordinal) || reason.StartsWith("Рекомендуется оставить",StringComparison.Ordinal)?"Не рекомендуется":"По задаче";
                    var recommendation=Pill(status,status=="Рекомендуется" || status=="Уже настроено"?"#9DD8C3":status=="Не рекомендуется"?"#E8B085":"#A5ACB8");recommendation.ToolTip=reason;
                    var badges=Flow(Pill(b.topic,"#A5ACB8"),Pill(RiskName(b.risk),RiskColor(b.risk)),recommendation);badges.MaxWidth=310;
                    if(b.irreversible)badges.Children.Add(Pill("Необратимые действия","#F58B94"));
                    var controls=new DockPanel{VerticalAlignment=VerticalAlignment.Top};DockPanel.SetDock(check,Dock.Right);controls.Children.Add(check);controls.Children.Add(badges);
                    var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
                    grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                    grid.Children.Add(info);grid.Children.Add(controls);Grid.SetColumn(controls,1);info.Margin=new Thickness(0,0,16,0);
                    grid.SizeChanged+=delegate{bool narrow=grid.ActualWidth<780;Grid.SetColumn(controls,narrow?0:1);Grid.SetRow(controls,narrow?1:0);controls.Margin=new Thickness(0,narrow?12:0,0,0);controls.HorizontalAlignment=narrow?HorizontalAlignment.Left:HorizontalAlignment.Right;};
                    list.Children.Add(Card(grid));
                }
                if(list.Children.Count==0)list.Children.Add(Card(Text("Подходящих блоков нет",18,true),Text("Измени поиск или фильтры. Выбранные скрытыми фильтрами блоки остаются в наборе.")));
                update();
            };
            var inspect=Button("Проверить мой ПК",async delegate {
                state.Text="Чтение оборудования и текущих настроек…";
                try{var report=await ReadHealth("Facts");if(request!=generation)return;machineFacts=report;state.Text=report.readErrors.Length==0?"Сведения обновлены: "+report.generatedAt:"Часть источников недоступна: "+String.Join("; ",report.readErrors);render();}
                catch(Exception e){if(request==generation)state.Text="Не удалось прочитать сведения. "+e.Message;}
            });
            var extra=new StackPanel();extra.Children.Add(Flow(Button("Импорт…",()=>{if(ImportSelection())render();}),Button("Экспорт…",ExportSelection),Button("Снять весь выбор",()=>{selection.Clear();SaveSelection();render();})));
            extra.Children.Add(Text("Оформление применяется с блоком B12. Автовыбор здесь сохраняет текущее оформление.",13));extra.Children.Add(style);
            var actions=Flow(inspect,preview,apply);actions.HorizontalAlignment=HorizontalAlignment.Right;actions.VerticalAlignment=VerticalAlignment.Center;
            panel.Children.Add(Card(ResponsivePair(summary,actions,820),state,planState,new Expander{Header=Text("Профиль, оформление и уровни риска",12),Content=new StackPanel{Children={RiskLegend(),extra}},Foreground=Color(Accent)}));
            panel.Children.Add(Text("Найти по названию или задаче",14,true));panel.Children.Add(query);panel.Children.Add(Flow(topic,risk,selectedOnly));panel.Children.Add(list);
            query.TextChanged+=delegate{quickSearch=query.Text;render();};topic.SelectionChanged+=delegate{render();};risk.SelectionChanged+=delegate{render();};selectedOnly.Click+=delegate{render();};
            style.SelectionChanged+=delegate{selectedVisual=Visuals[style.SelectedIndex];SaveSelection();update();};render();
        }
        bool ImportSelection()
        {
            if(offline)return false;var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Профиль WinPulse|*.json"};if(dialog.ShowDialog(window)!=true)return false;
            var data=ReadProfile(dialog.FileName);selection.Clear();selection.UnionWith(data.blocks);selectedVisual=data.visual;SaveSelection();Navigate(Pages[10]);return false;
        }
        void ExportSelection()
        {
            if(offline)return;var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Профиль WinPulse|*.json",FileName="WinPulse-my-tweaks.json"};if(dialog.ShowDialog(window)==true)File.WriteAllText(dialog.FileName,json.Serialize(CurrentProfile()),new UTF8Encoding(false));
        }
        void CheckSelection()
        {
            ValidateProfile(new SelectedProfile{schemaVersion=1,blocks=new[]{"B12","B69"},visual="Keep"});
            foreach(string[] ids in new[]{new[]{"B00"},new[]{"B12","B12"},new[]{"B12&echo"}}){
                bool rejected=false;try{ValidateProfile(new SelectedProfile{schemaVersion=1,blocks=ids,visual="Keep"});}catch(InvalidDataException){rejected=true;}if(!rejected)throw new InvalidDataException("Проверка профиля не отклонила недопустимые блоки.");
            }
            if(!ValidSelectionArguments("12,69") || ValidSelectionArguments("12&whoami") || ValidSelectionArguments("12,12") || ValidSelectionArguments("99"))throw new InvalidDataException("Ошибка проверки аргументов набора.");
            string before=Fingerprint();selection.Add("B12");if(before==Fingerprint())throw new InvalidDataException("Предпросмотр не учитывает изменения набора.");selection.Clear();
            if(catalog.blocks.Any(b=>b.risk<1 || b.risk>4 || String.IsNullOrWhiteSpace(b.benefit) || String.IsNullOrWhiteSpace(b.rollback)))throw new InvalidDataException("Не все блоки имеют пояснения и риск.");
        }
    }
}
// END OF FILE | Всего твиков в файле: 0
