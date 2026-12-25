using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;

namespace PsychomotorTesting.Desktop.Views.Preview;
internal sealed class BirthDateFields : StackPanel
{
    private readonly ComboBox _day,_month,_year;
    private readonly TextBlock _age;
    private readonly List<Action> _hints=new();
    internal BirthDateFields(string? date)
    {
        var now=DateTime.Today;
        var years=Enumerable.Range(1900,now.Year-1900-18+1).Reverse().Select(x=>x.ToString(CultureInfo.InvariantCulture)).ToArray();
        // Use the existing rounded dropdown style rather than the Windows calendar popup.
        _day=Select(Enumerable.Range(1,31).Select(x=>x.ToString("00",CultureInfo.InvariantCulture)),0,70);
        _month=Select(Enumerable.Range(1,12).Select(x=>CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(x)),0,90);
        _year=Select(years,0,100);
        _day.SelectedIndex=_month.SelectedIndex=_year.SelectedIndex=-1;
        // One row, same width as the other inputs. The word Day, Month or Year sits inside the empty box.
        Width=300;
        var row=new Grid();
        double[] weights={1,1.35,1.25};
        var parts=new[]{("Day",_day),("Month",_month),("Year",_year)};
        for(int i=0;i<parts.Length;i++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(weights[i],GridUnitType.Star)});
            if(i<2)row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(8)});
            var box=parts[i].Item2;box.Width=double.NaN;box.HorizontalAlignment=HorizontalAlignment.Stretch;
            System.Windows.Automation.AutomationProperties.SetName(box,parts[i].Item1);
            var hint=new TextBlock{Text=parts[i].Item1,Foreground=B("#9A8B8E"),FontSize=14,Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
            void Sync(){hint.Visibility=box.SelectedIndex<0?Visibility.Visible:Visibility.Collapsed;}
            box.SelectionChanged+=(_,_)=>Sync();
            var cell=new Grid();cell.Children.Add(box);cell.Children.Add(hint);
            Grid.SetColumn(cell,i*2);row.Children.Add(cell);
            _hints.Add(Sync);
        }
        Children.Add(row);
        _age=Note("Age: —  ·  18+ required");_age.Margin=new Thickness(2,7,0,0);Children.Add(_age);
        _day.SelectionChanged+=(_,_)=>UpdateAge();
        _month.SelectionChanged+=(_,_)=>UpdateDays();
        _year.SelectionChanged+=(_,_)=>UpdateDays();
        if(DateTime.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var existing))
        {
            _year.SelectedItem=existing.Year.ToString(CultureInfo.InvariantCulture);
            _month.SelectedIndex=existing.Month-1;
            _day.SelectedIndex=existing.Day-1;
        }
        foreach(var sync in _hints)sync();
        UpdateAge();
    }
    private void UpdateDays()
    {
        if(_month.SelectedIndex<0||_year.SelectedItem is not string year)return;
        var old=_day.SelectedIndex;
        int count=DateTime.DaysInMonth(int.Parse(year,CultureInfo.InvariantCulture),_month.SelectedIndex+1);
        _day.ItemsSource=Enumerable.Range(1,count).Select(x=>x.ToString("00",CultureInfo.InvariantCulture)).ToArray();
        _day.SelectedIndex=old<count?old:-1;
        UpdateAge();
    }
    private bool TryGetDate(out DateTime date)
    {
        date=default;
        if(_day.SelectedIndex<0||_month.SelectedIndex<0||_year.SelectedItem is not string year)return false;
        var y=int.Parse(year,CultureInfo.InvariantCulture);var m=_month.SelectedIndex+1;var d=_day.SelectedIndex+1;
        if(d>DateTime.DaysInMonth(y,m))return false;
        date=new DateTime(y,m,d);return true;
    }
    private void UpdateAge()
    {
        if(!TryGetDate(out var date)){_age.Text="Age: —  ·  18+ required";return;}
        var today=DateTime.Today;int age=today.Year-date.Year;
        if(date>today.AddYears(-age))age--;
        _age.Text="Age: "+age+" years"+(date>today.AddYears(-18)?" · Must be 18 or older":"");
    }
    internal bool TryGetAdultDate(out string value)
    {
        value="";
        if(!TryGetDate(out var date)||date>DateTime.Today.AddYears(-18))return false;
        value=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);return true;
    }
}
