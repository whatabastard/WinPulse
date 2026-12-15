using System;
using System.IO;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace WinPulseDesktop
{
    sealed partial class Shell
    {
        const string Accent="#DBAA82";
        string quickSearch="";
        TextBox tweakSearch;

        static TextBlock Type(string value,string key)
        {
            var text=new TextBlock{Text=value,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)};
            text.SetResourceReference(FrameworkElement.StyleProperty,key);return text;
        }
        static Border Pill(string value,string tint)
        {
            return new Border{Background=Color("#222A33"),BorderBrush=Color(tint),BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(6),Padding=new Thickness(8,4,8,4),Margin=new Thickness(0,0,8,4),
                Child=new TextBlock{Text=value,FontSize=11,FontWeight=FontWeights.Medium,Foreground=Color(tint)}};
        }
        static StackPanel Kpi(string label,out TextBlock number,string tint=Accent)
        {
            var stack=new StackPanel{Margin=new Thickness(0,0,24,8)};
            number=Type("0","KpiText");number.Foreground=Color(tint);stack.Children.Add(number);
            stack.Children.Add(Type(label,"MetaText"));return stack;
        }
        static Grid ResponsivePair(UIElement left,UIElement right,double breakpoint=720)
        {
            var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            grid.Children.Add(left);grid.Children.Add(right);
            Action arrange=delegate{
                bool narrow=grid.ActualWidth>0 && grid.ActualWidth<breakpoint;
                Grid.SetColumn(right,narrow?0:1);Grid.SetRow(right,narrow?1:0);
                grid.ColumnDefinitions[1].Width=narrow?new GridLength(0):new GridLength(1,GridUnitType.Star);
                var a=left as FrameworkElement;var b=right as FrameworkElement;
                if(a!=null)a.Margin=new Thickness(0,0,narrow?0:16,narrow?16:0);
                if(b!=null)b.Margin=new Thickness(0);
            };
            grid.SizeChanged+=delegate{arrange();};arrange();return grid;
        }
        void WireQuickSearch()
        {
            var search=Find<TextBox>("QuickSearch");
            search.KeyDown+=(s,e)=>{
                if(e.Key==Key.Enter){quickSearch=search.Text.Trim();Navigate(Pages[10]);window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(delegate{if(tweakSearch!=null){tweakSearch.Focus();tweakSearch.CaretIndex=tweakSearch.Text.Length;}}));e.Handled=true;}
                if(e.Key==Key.Escape){search.Clear();e.Handled=true;}
            };
            window.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control){search.Focus();search.SelectAll();e.Handled=true;}
            };
            Find<Button>("RestoreStatus").Click+=delegate{Navigate(Pages[5]);RefreshRestoreStatus();};
        }
        sealed class RestoreState
        {
            public string Label,Detail;public bool Available;
        }
        static RestoreState ReadRestoreState()
        {
            try{
                using(var source=new ManagementObjectSearcher(new ManagementScope(@"\\.\root\default"),new ObjectQuery("SELECT CreationTime,Description FROM SystemRestore"))){
                    source.Options.Timeout=TimeSpan.FromSeconds(4);
                    using(var result=source.Get()){
                        DateTime? latest=null;string description="";
                        foreach(ManagementObject item in result)using(item){
                            DateTime at=ManagementDateTimeConverter.ToDateTime(Convert.ToString(item["CreationTime"]));
                            if(!latest.HasValue || at>latest.Value){latest=at;description=Convert.ToString(item["Description"]);}
                        }
                        if(latest.HasValue)return new RestoreState{Available=true,Label="Точка: "+latest.Value.ToString("dd.MM HH:mm"),
                            Detail="Найдена точка восстановления: "+latest.Value.ToString("dd.MM.yyyy HH:mm")+". "+description+"\nНаличие точки не гарантирует успешный откат. Перед изменениями создай свежую и сохрани важные файлы."};
                        return new RestoreState{Label="Точка: не найдена",Detail="Доступных точек восстановления не найдено. Открой восстановление и проверь защиту системного диска."};
                    }
                }
            }catch(Exception e){return new RestoreState{Label="Точка: не проверена",Detail="Windows не предоставила список точек. "+e.Message+"\nОткрой раздел восстановления. Отсутствие доступа не означает отсутствие точки."};}
        }
        async void RefreshRestoreStatus()
        {
            var badge=Find<Button>("RestoreStatus");
            if(offline){badge.Content="Точка: не проверена";badge.ToolTip="Офлайн-просмотр. Состояние восстановления не запрашивалось.";return;}
            badge.Content="Точка: проверка";
            var state=await Task.Run((Func<RestoreState>)ReadRestoreState);
            if(closed)return;
            badge.Content=state.Label;badge.Foreground=Color(state.Available?"#9DD8C3":"#E8B085");badge.ToolTip=state.Detail;
            AutomationProperties.SetName(badge,"Точка восстановления. "+state.Label);
        }
        static void WireAmbient(Window owner,bool still)
        {
            var mesh=(FrameworkElement)owner.FindName("BackgroundMesh");
            if(mesh==null || still)return;
            var shift=new TranslateTransform();mesh.RenderTransform=shift;
            Action run=delegate{
                if(!Motion || !owner.IsActive){shift.BeginAnimation(TranslateTransform.XProperty,null);return;}
                shift.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-8,8,TimeSpan.FromSeconds(16)){
                    AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
            };
            owner.Activated+=delegate{run();};owner.Deactivated+=delegate{run();};owner.Loaded+=delegate{run();};
            owner.Closed+=delegate{shift.BeginAnimation(TranslateTransform.XProperty,null);};
        }
    }
}
