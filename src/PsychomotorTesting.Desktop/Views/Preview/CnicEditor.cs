using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PsychomotorTesting.Infrastructure.Authentication;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;

namespace PsychomotorTesting.Desktop.Views.Preview;

// Formatting is cosmetic; the storage service independently validates the canonical value.
internal sealed class CnicEditor : StackPanel
{
    private readonly TextBox _input;
    private readonly TextBlock _hint,_error;
    private readonly Border _outline;
    private bool _formatting, _validateOnEdit;
    internal string Value => _input.Text;
    internal CnicEditor(string? existing)
    {
        Width=300;
        _input=Input(CandidateIdentity.FormatCnic(existing??""),300);
        _input.MaxLength=15;
        System.Windows.Automation.AutomationProperties.SetName(_input,"CNIC number");
        _hint=new TextBlock{Text="XXXXX-XXXXXXX-X",Foreground=B("#9A8B8E"),FontSize=14,
            Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        _outline=new Border{CornerRadius=new CornerRadius(9),BorderThickness=new Thickness(0),BorderBrush=B("#9B1226"),IsHitTestVisible=false};
        var grid=new Grid();
        grid.Children.Add(_input);grid.Children.Add(_hint);grid.Children.Add(_outline);
        _error=Text("",12,false,B("#9B1226"));_error.Margin=new Thickness(3,5,0,0);_error.Visibility=Visibility.Collapsed;
        Children.Add(grid);Children.Add(_error);
        _hint.Visibility=_input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        _input.TextChanged+=(_,_)=>FormatEditedText();
        _input.LostKeyboardFocus+=(_,_)=>{_validateOnEdit=true;Validate();};
        _input.PreviewTextInput+=(_,e)=>{
            e.Handled=true;
            if(!e.Text.All(char.IsAsciiDigit) || DigitCountAfterReplace(e.Text)>13)
            {ShowError("CNIC must contain exactly 13 digits.");return;}
            ReplaceSelection(e.Text);
        };
        _input.PreviewKeyDown+=(_,e)=>{
            if(e.Key!=Key.Back && e.Key!=Key.Delete)return;
            e.Handled=true;
            var digits=new string(_input.Text.Where(char.IsAsciiDigit).ToArray());
            int first=_input.Text[.._input.SelectionStart].Count(char.IsAsciiDigit);
            int count=_input.SelectedText.Count(char.IsAsciiDigit);
            if(count==0)
            {
                if(e.Key==Key.Back && first>0){first--;count=1;}
                else if(e.Key==Key.Delete && first<digits.Length)count=1;
            }
            if(count>0)ApplyDigits(digits.Remove(first,count),first);
        };
        System.Windows.DataObject.AddPastingHandler(_input,(_,e)=>{
            var raw=e.DataObject.GetData(DataFormats.UnicodeText) as string;
            if(raw is null){e.CancelCommand();ShowError("Paste CNIC digits only.");return;}
            var trimmed=raw.Trim();
            var digits=new string(trimmed.Where(char.IsAsciiDigit).ToArray());
            if((trimmed!=digits && (digits.Length!=13 || trimmed!=CandidateIdentity.FormatCnic(digits)))
                || DigitCountAfterReplace(digits)>13)
            {e.CancelCommand();ShowError("Use XXXXX-XXXXXXX-X or 13 digits.");return;}
            e.CancelCommand();
            ReplaceSelection(digits);
        });
    }
    private int DigitCountAfterReplace(string digits) =>
        _input.Text.Count(char.IsAsciiDigit)-_input.SelectedText.Count(char.IsAsciiDigit)+digits.Count(char.IsAsciiDigit);
    private void ReplaceSelection(string insertion)
    {
        var digits=new string(_input.Text.Where(char.IsAsciiDigit).ToArray());
        int first=_input.Text[.._input.SelectionStart].Count(char.IsAsciiDigit);
        int count=_input.SelectedText.Count(char.IsAsciiDigit);
        ApplyDigits(digits.Remove(first,count).Insert(first,insertion),first+insertion.Length);
    }
    private void FormatEditedText()
    {
        if(_formatting)return;
        string old=_input.Text;
        int caret=Math.Min(_input.CaretIndex,old.Length);
        ApplyDigits(new string(old.Where(char.IsAsciiDigit).Take(13).ToArray()),old[..caret].Count(char.IsAsciiDigit));
    }
    private void ApplyDigits(string digits,int before)
    {
        var formatted=digits;
        if(digits.Length>=5)formatted=digits[..5]+"-"+digits[5..];
        if(digits.Length>=12)formatted=formatted[..13]+"-"+formatted[13..];
        _formatting=true;
        try
        {
            if(formatted!=_input.Text)_input.Text=formatted;
            int pos=0,n=0;
            while(pos<formatted.Length && n<before){if(char.IsAsciiDigit(formatted[pos]))n++;pos++;}
            if(pos<formatted.Length && formatted[pos]=='-')pos++;
            _input.CaretIndex=pos;
        }
        finally{_formatting=false;}
        _hint.Visibility=digits.Length==0?Visibility.Visible:Visibility.Collapsed;
        if(_validateOnEdit)Validate();else ClearError();
    }
    internal bool Validate()
    {
        _validateOnEdit=true;
        try{_ = CandidateIdentity.NormalizeCnic(Value);ClearError();return true;}
        catch(ArgumentException){ShowError("Enter all 13 CNIC digits.");return false;}
    }
    internal void ShowError(string message)
    {
        _error.Text=message;_error.Visibility=Visibility.Visible;
        _outline.BorderThickness=new Thickness(2);
    }
    private void ClearError(){_error.Visibility=Visibility.Collapsed;_outline.BorderThickness=new Thickness(0);}
    internal void FocusInput()=>_input.Focus();
}
