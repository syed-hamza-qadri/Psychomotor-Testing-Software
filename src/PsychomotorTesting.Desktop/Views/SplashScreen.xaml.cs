using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PsychomotorTesting.Desktop.Views;

public partial class SplashScreen : Window
{
    public SplashScreen()
    {
        InitializeComponent();
        AddSpacedCapitals("ALLIED RENTAL SERVICES LIMITED");
    }

    // WPF text has no letter spacing, so each letter gets its own small gap.
    private void AddSpacedCapitals(string text)
    {
        foreach (var letter in text)
        {
            if (letter == ' ') { Tagline.Children.Add(new Border { Width = 9 }); continue; }
            Tagline.Children.Add(new TextBlock
            {
                Text = letter.ToString(), FontSize = 12, FontWeight = FontWeights.Medium,
                Foreground = Brushes.White, Margin = new Thickness(0, 0, 2.6, 0)
            });
        }
    }
}
