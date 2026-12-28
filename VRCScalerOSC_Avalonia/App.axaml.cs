using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using VRCScalerOSC.Controller;
using VRCScalerOSC.ViewModel;
using VRCScalerOSC_Avalonia.View;

namespace VRCScalerOSC_Avalonia
{
    public class App : Application
    {
        public override void Initialize() => AvaloniaXamlLoader.Load(this);

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                Controller_Scaler controller = new(
                    Controller_ScalerSetting.ImportCustomSetting(AppEnvironment.FindSettingFile()),
                    new ViewModel_Scaler());
                desktop.MainWindow = new ScalerWindow(controller);
            }
            base.OnFrameworkInitializationCompleted();
        }
    }
}
