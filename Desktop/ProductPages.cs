using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WinPulseDesktop
{
    sealed partial class Shell
    {
        void Home(StackPanel panel)
        {
            var copy=new StackPanel();
            copy.Children.Add(Flow(Badge("7.13 Release"),Badge("69 блоков с пояснениями")));
            copy.Children.Add(Text("Твой Windows.\nОсознанная настройка.",34,true));
            copy.Children.Add(Text("Разберись, что мешает работе. Выбери изменения, проверь последствия и сравни результат.",16));
            copy.Children.Add(Flow(Button("Начать с проверки",()=>Navigate(Pages[1]),true),Button("Выборочные твики",()=>Navigate(Pages[10]))));
            var hero=new DockPanel{MinHeight=240};
            var mark=new Image{Source=(ImageSource)window.Resources["WireMark"],Width=285,Margin=new Thickness(6,0,0,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
            hero.SizeChanged+=delegate{mark.Width=hero.ActualWidth<760?170:285;};
            ApplyMarkPose(mark);DockPanel.SetDock(mark,Dock.Right);hero.Children.Add(mark);hero.Children.Add(copy);
            panel.Children.Add(Card(hero));
            var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.25,GridUnitType.Star)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            var left=Card(Text("01   Сначала узнай состояние",20,true),Text("Ошибки устройств, стабильность, сеть и свободное место. Проверка помогает выбрать задачу до применения твиков."),Flow(Button("Проверить драйверы",()=>OpenTool("DRIVERS",Pages[7])),Button("Все проверки",()=>Navigate(Pages[7]))));
            var right=Card(Text("02   Выбери нужное",20,true),Text("Польза, риск, подготовка и откат у каждого блока. Максимум остается доступен с подробным составом."),Flow(Button("Сравнить режимы",()=>Navigate(Pages[1]))));
            Grid.SetColumn(right,1);grid.Children.Add(left);grid.Children.Add(right);panel.Children.Add(grid);
            panel.Children.Add(Card(Text("Рабочая среда",19,true),hardwareRows=new StackPanel()));DrawHardware();
            panel.Children.Add(Card(Text("До и после",19,true),Text("Сохрани важные файлы. Сними исходный замер. Меняй один понятный набор за раз. После перезагрузки повтори ту же задачу. Больше выбранных блоков не означает больше производительности."),Flow(Button("Измерения",()=>Navigate(Pages[8])),Button("Восстановление",()=>Navigate(Pages[5])),Button("Автозагрузка",()=>Navigate(Pages[3])))));
        }
        void Profiles(StackPanel panel)
        {
            panel.Children.Add(Card(Text("Первый запуск: четыре понятных шага",22,true),
                Text("1. Проверь ПК и найди конкретную задачу: сбой, фоновые приложения, отклик или место на диске.\n2. Сохрани важные файлы. Точка восстановления помогает вернуть настройки, но не заменяет резервную копию.\n3. Изучи состав и запусти предпросмотр. Пропуск означает, что операция не будет выполнена.\n4. Применяй после проверки. Перезагрузи ПК по запросу и сравни ту же задачу в одинаковых условиях.",15),
                Flow(Button("Диагностика",()=>Navigate(Pages[7])),Button("Самостоятельно выбрать блоки",()=>Navigate(Pages[10])))));
            var picker=Picker("Режим",Modes,Array.IndexOf(Modes,mode));
            var style=Picker("Оформление",VisualLabels,Array.IndexOf(Visuals,visual));
            var note=Text("",16);var risks=Text("",14,true);var contents=new StackPanel();var visualNote=Text("",14);
            Action refresh=delegate {
                note.Text=catalog.modes[mode]+(mode=="MAXIMUM"?" Maximum включает изменения защиты, служб и загрузчика. Его объем не гарантирует лучший результат. Требуется Advanced Mode в настройках.":mode=="EXPERIMENTAL"?" Каждый эксперимент запускается отдельно. Требуется Advanced Mode.":" Начни с состава: даже базовый профиль может затронуть нужные тебе функции.");
                var blocks=catalog.blocks.Where(b=>catalog.modeBlocks[mode].Contains(b.id)).ToArray();
                risks.Text="Блоков: "+blocks.Length+"   ·   Высокий и критический риск: "+blocks.Count(b=>b.risk>=3)+"   ·   С необратимыми действиями: "+blocks.Count(b=>b.irreversible);
                contents.Children.Clear();foreach(var b in blocks){
                    var exp=new Expander{Header=Text(b.id+"   "+Friendly(b)+"   |   "+RiskName(b.risk),14),Foreground=Color(RiskColor(b.risk)),Margin=new Thickness(0,4,0,4)};
                    exp.Expanded+=delegate{if(exp.Content==null)exp.Content=Guidance(b);};contents.Children.Add(exp);
                }
                visualNote.Text=catalog.visualProfiles[visual];
            };
            picker.SelectionChanged+=delegate{mode=Modes[picker.SelectedIndex];refresh();};style.SelectionChanged+=delegate{visual=Visuals[style.SelectedIndex];refresh();};refresh();
            panel.Children.Add(Card(Text("Режим и последствия",21,true),picker,note,risks,new Expander{Header=Text("Разобрать состав и риски",16,true),Content=contents,Foreground=Color("#E4E7F0")}));
            panel.Children.Add(Card(Text("Оформление Windows",19,true),style,visualNote));
            panel.Children.Add(Card(Text("Проверка перед запуском",20,true),Text("Предпросмотр запускает защитные проверки и показывает план. Для записи нажми «Применить» отдельно. Движок снова проверит ограничения, запросит подтверждения и подготовит восстановление. Вопросы в интерактивных профилях могут потребовать повторного ответа."),
                Flow(Button("Предпросмотр",()=>RunEngine(mode,true),true),Button("Применить…",()=>RunEngine(mode,false)))));
        }
    }
}
// END OF FILE | Всего твиков в файле: 0
