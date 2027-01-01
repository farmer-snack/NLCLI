using ClassIsland.Core.Abstractions.Controls;

namespace ClassIsland.Controls.ActionSettingsControls;

/// <summary>
/// fork 行动设置控件基类：提供一个公开的 <see cref="CurrentSettings"/>，
/// 供纯代码构建的绑定使用（基类里的 Settings 是 protected，反射绑定不一定能访问）。
/// </summary>
public abstract class ForkActionSettingsControlBase<TSettings> : ActionSettingsControlBase<TSettings>
    where TSettings : class
{
    public TSettings CurrentSettings => Settings;
}
