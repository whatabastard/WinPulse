using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace WinPulseDesktop
{
    sealed partial class Shell
    {
        void Home(StackPanel panel)
        {
            var copy=new StackPanel();
            copy.Children.Add(Flow(Badge("7.13.1 Release"),Badge("69 блоков с пояснениями")));
            copy.Children.Add(Text("Твой Windows.\nОсознанная настройка.",30,true));
            copy.Children.Add(Text("Проверь состояние. Выбери изменения. Сравни результат.",14));
            copy.Children.Add(Flow(Button("Начать с проверки",()=>Navigate(Pages[1]),true),Button("Выборочные твики",()=>Navigate(Pages[10]))));
            var hero=new DockPanel{MinHeight=208};
            var mark=new Image{Source=(ImageSource)window.Resources["WireMark"],Width=252,Margin=new Thickness(8,0,0,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
            hero.SizeChanged+=delegate{mark.Width=hero.ActualWidth<720?144:252;};
            ApplyMarkPose(mark);DockPanel.SetDock(mark,Dock.Right);hero.Children.Add(mark);hero.Children.Add(copy);
            panel.Children.Add(Card(hero));
            panel.Children.Add(Type("Рабочая среда","CardTitle"));
            var tiles=new UniformGrid{Columns=3,Margin=new Thickness(0,8,-8,8)};hardwareRows=tiles;
            tiles.SizeChanged+=delegate{tiles.Columns=tiles.ActualWidth<760?2:3;};
            panel.Children.Add(tiles);DrawHardware();
            var left=Card(Type("01   Найди конкретную задачу","CardTitle"),Text("Ошибки устройств, стабильность, сеть и место на диске."),Flow(Button("Проверить драйверы",()=>OpenTool("DRIVERS",Pages[7])),Button("Все проверки",()=>Navigate(Pages[7]))));
            var right=Card(Type("02   Выбери нужное","CardTitle"),Text("Польза, риск и откат у каждого блока. Состав Максимума доступен до запуска."),Flow(Button("Сравнить режимы",()=>Navigate(Pages[1])),Button("Измерения",()=>Navigate(Pages[8]))));
            panel.Children.Add(ResponsivePair(left,right));
            panel.Children.Add(Card(Type("До и после","CardTitle"),Text("Сохрани важные файлы. Сними исходный замер. После перезагрузки повтори ту же задачу."),
                new Expander{Header=Text("Как сравнивать результат",13),Foreground=Color(Accent),Content=Text("Меняй один понятный набор за раз. Сохрани одинаковые условия замера: питание, приложения, нагрузку и версию игры. Больше выбранных блоков не означает больше производительности. Точка восстановления не заменяет резервную копию.")},
                Flow(Button("Восстановление",()=>Navigate(Pages[5])),Button("Автозагрузка",()=>Navigate(Pages[3])))));
        }
        void Profiles(StackPanel panel)
        {
            var steps=new Grid();for(int i=0;i<4;i++)steps.ColumnDefinitions.Add(new ColumnDefinition());
            for(int i=0;i<2;i++)steps.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            string[][] labels={new[]{"Проверь ПК","Найди задачу: сбой, фон, отклик или место на диске."},new[]{"Подготовь возврат","Сохрани файлы и создай свежую точку восстановления."},new[]{"Изучи план","Посмотри состав, риски и причины пропусков."},new[]{"Сравни результат","Примени набор. Перезагрузи и повтори исходный замер."}};
            for(int i=0;i<4;i++){
                var number=Type((i+1).ToString("00"),"KpiText");number.Margin=new Thickness(0,0,0,8);
                var card=Card(number,Type(labels[i][0],"CardTitle"),Text(labels[i][1]));card.MinHeight=156;card.Margin=new Thickness(0,0,i<3?12:0,16);Grid.SetColumn(card,i);steps.Children.Add(card);
            }
            steps.SizeChanged+=delegate{
                bool narrow=steps.ActualWidth<760;
                for(int i=0;i<4;i++){Grid.SetColumn(steps.Children[i],narrow?i%2:i);Grid.SetRow(steps.Children[i],narrow?i/2:0);((FrameworkElement)steps.Children[i]).Margin=new Thickness(0,0,(narrow?i%2==0:i<3)?12:0,16);steps.ColumnDefinitions[i].Width=narrow && i>1?new GridLength(0):new GridLength(1,GridUnitType.Star);}
            };
            panel.Children.Add(steps);
            panel.Children.Add(Flow(Button("Диагностика",()=>Navigate(Pages[7])),Button("Выбрать блоки вручную",()=>Navigate(Pages[10]))));
            var picker=Picker("Режим",Modes,Array.IndexOf(Modes,mode));
            var style=Picker("Оформление",VisualLabels,Array.IndexOf(Visuals,visual));
            var note=Text("",13);var contents=new StackPanel();var visualNote=Text("",13);
            TextBlock count,high,permanent;
            var metrics=Row(Kpi("Блоков",out count),Kpi("Высокий риск*",out high,"#E8B085"),Kpi("Необратимые**",out permanent,"#F58B94"));
            metrics.VerticalAlignment=VerticalAlignment.Center;
            Action refresh=delegate {
                note.Text=mode=="MAXIMUM"?"Максимум меняет защиту, службы и загрузчик. Требуется Advanced Mode. Объем не гарантирует лучший результат.":mode=="EXPERIMENTAL"?"Эксперименты запускаются отдельно. Нужны конкретная проблема, замер и Advanced Mode.":catalog.modes[mode];
                var blocks=catalog.blocks.Where(b=>catalog.modeBlocks[mode].Contains(b.id)).ToArray();
                count.Text=blocks.Length.ToString();high.Text=blocks.Count(b=>b.risk>=3).ToString();permanent.Text=blocks.Count(b=>b.irreversible).ToString();
                contents.Children.Clear();foreach(var b in blocks){
                    var exp=new Expander{Header=Text(b.id+"   "+Friendly(b)+"   |   "+RiskName(b.risk),13),Foreground=Color(RiskColor(b.risk)),Margin=new Thickness(0,4,0,4)};
                    exp.Expanded+=delegate{if(exp.Content==null)exp.Content=Guidance(b);};contents.Children.Add(exp);
                }
                visualNote.Text=catalog.visualProfiles[visual];
            };
            picker.SelectionChanged+=delegate{mode=Modes[picker.SelectedIndex];refresh();};style.SelectionChanged+=delegate{visual=Visuals[style.SelectedIndex];refresh();};refresh();
            var choice=new StackPanel();choice.Children.Add(picker);choice.Children.Add(note);
            panel.Children.Add(Card(Type("Режим и последствия","CardTitle"),ResponsivePair(choice,metrics,780),
                Text("* Высокий и критический риск. ** Блоки с действиями, которые нельзя полностью вернуть.",11),
                new Expander{Header=Text("Разобрать состав и риски",13,true),Content=contents,Foreground=Color(Accent)}));
            panel.Children.Add(Card(Type("Оформление Windows","CardTitle"),style,visualNote));
            panel.Children.Add(Card(Type("Проверка перед запуском","CardTitle"),Text("Предпросмотр показывает план и пропуски. Применение запускается отдельно и повторяет проверки."),
                new Expander{Header=Text("Что происходит до записи",13),Foreground=Color(Accent),Content=Text("Движок проверит ограничения, запросит подтверждения и подготовит восстановление. В интерактивных профилях вопросы могут повториться. Пропущенная операция не считается примененной.")},
                Flow(Button("Предпросмотр",()=>RunEngine(mode,true),true),Button("Применить...",()=>RunEngine(mode,false)))));
        }
    }
}
