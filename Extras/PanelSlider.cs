using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace DeskHaven.Extras;

/// <summary>
/// The slider of the Studio design (thin track, colored fill, white knob with a colored core),
/// used in all of DeskHaven's own windows instead of the plain Windows slider.
/// </summary>
internal static class PanelSlider
{
    const string Xaml = @"
<Style TargetType='Slider' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Setter Property='Focusable' Value='False' />
  <Setter Property='IsMoveToPointEnabled' Value='True' />
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='Slider'>
        <Grid Height='22' Background='Transparent' UseLayoutRounding='False'>
          <Border Height='4' CornerRadius='2' Background='#26FFFFFF' VerticalAlignment='Center' />
          <Track x:Name='PART_Track'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
                <RepeatButton.Template>
                  <ControlTemplate TargetType='RepeatButton'>
                    <Grid Background='Transparent'>
                      <Border Height='4' CornerRadius='2' Background='#FF5AA0FF' VerticalAlignment='Center' Margin='0,0,-7,0' />
                    </Grid>
                  </ControlTemplate>
                </RepeatButton.Template>
              </RepeatButton>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
                <RepeatButton.Template>
                  <ControlTemplate TargetType='RepeatButton'><Grid Background='Transparent' /></ControlTemplate>
                </RepeatButton.Template>
              </RepeatButton>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb Focusable='False'>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Grid Width='16' Height='16' Background='Transparent'>
                      <Ellipse Width='14' Height='14' Fill='White' />
                      <Ellipse Width='6' Height='6' Fill='#FF5AA0FF' />
                    </Grid>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

    static Style? _style;

    public static Style Style => _style ??= (Style)XamlReader.Parse(Xaml);

    /// <summary>The same slider in another of Studio's colors.</summary>
    public static Slider Apply(Slider s, System.Windows.Media.Color accent)
    {
        s.Style = (Style)XamlReader.Parse(Xaml.Replace("#FF5AA0FF", accent.ToString()));
        return s;
    }

    public static Slider Apply(Slider s)
    {
        s.Style = Style;
        return s;
    }
}
