using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;

namespace DeskHaven.Extras;

/// <summary>Buttons, switches and scroll bar in the look of the Studio design, for DeskHaven's own windows.</summary>
internal static class StudioControls
{
    const string Ns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";

    static Style? _button, _switch, _scroll;

    /// <summary>Rounded tonal button; colors come from Background and BorderBrush.</summary>
    public static Style Button => _button ??= Parse($@"
<Style TargetType='Button' {Ns}>
  <Setter Property='Focusable' Value='False' />
  <Setter Property='Cursor' Value='Hand' />
  <Setter Property='Template'><Setter.Value>
    <ControlTemplate TargetType='Button'>
      <Grid>
        <Border CornerRadius='10' Background='{{TemplateBinding Background}}' BorderBrush='{{TemplateBinding BorderBrush}}' BorderThickness='1.5' />
        <Border x:Name='Shine' CornerRadius='10' Background='#18FFFFFF' Opacity='0' />
        <ContentPresenter Margin='{{TemplateBinding Padding}}' HorizontalAlignment='Center' VerticalAlignment='Center' />
      </Grid>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Shine' Property='Opacity' Value='1' /></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4' /></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate>
  </Setter.Value></Setter>
</Style>");

    /// <summary>A check box drawn as a switch; Tag is the color it has when on.</summary>
    public static Style Switch => _switch ??= Parse($@"
<Style TargetType='CheckBox' {Ns}>
  <Setter Property='Focusable' Value='False' />
  <Setter Property='Cursor' Value='Hand' />
  <Setter Property='Template'><Setter.Value>
    <ControlTemplate TargetType='CheckBox'>
      <DockPanel Background='Transparent'>
        <Grid DockPanel.Dock='Right' Width='34' Height='20' Margin='10,0,4,0' VerticalAlignment='Center'>
          <Border x:Name='Track' CornerRadius='10' Background='#26FFFFFF' />
          <Ellipse x:Name='Knob' Width='14' Height='14' Fill='White' HorizontalAlignment='Left' Margin='3,0' />
        </Grid>
        <ContentPresenter VerticalAlignment='Center' />
      </DockPanel>
      <ControlTemplate.Triggers>
        <Trigger Property='IsChecked' Value='True'>
          <Setter TargetName='Track' Property='Background' Value='{{Binding Tag, RelativeSource={{RelativeSource TemplatedParent}}}}' />
          <Setter TargetName='Knob' Property='HorizontalAlignment' Value='Right' />
        </Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4' /></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate>
  </Setter.Value></Setter>
</Style>");

    /// <summary>A thin vertical scroll bar without arrows.</summary>
    public static Style ScrollBar => _scroll ??= Parse($@"
<Style TargetType='ScrollBar' {Ns}>
  <Setter Property='Width' Value='8' />
  <Setter Property='MinWidth' Value='8' />
  <Setter Property='Template'><Setter.Value>
    <ControlTemplate TargetType='ScrollBar'>
      <Grid Background='Transparent'>
        <Track x:Name='PART_Track' IsDirectionReversed='True'>
          <Track.Thumb>
            <Thumb>
              <Thumb.Template>
                <ControlTemplate TargetType='Thumb'><Border Background='#40FFFFFF' CornerRadius='3' Margin='1,2' /></ControlTemplate>
              </Thumb.Template>
            </Thumb>
          </Track.Thumb>
        </Track>
      </Grid>
    </ControlTemplate>
  </Setter.Value></Setter>
</Style>");

    static Style Parse(string xaml) => (Style)XamlReader.Parse(xaml);

    /// <summary>Asks Windows for a dark title bar; older versions ignore this.</summary>
    public static void DarkTitle(Window window)
    {
        int on = 1;
        DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, 20, ref on, sizeof(int));
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
