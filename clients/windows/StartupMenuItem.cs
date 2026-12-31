using System.Security;

namespace Destructor.Windows;

internal sealed class StartupMenuItem(StartupRegistration startup)
    : ToolStripMenuItem("Запускать при входе в Windows")
{
    public void ReadState()
    {
        try
        {
            CheckState = startup.IsEnabled() ? CheckState.Checked : CheckState.Unchecked;
            Enabled = true;
            ToolTipText = "При входе Destructor будет ждать в трее.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            CheckState = CheckState.Indeterminate;
            Enabled = false;
            ToolTipText = "Запись автозапуска недоступна или принадлежит другой копии Destructor.";
        }
    }

    protected override void OnClick(EventArgs e)
    {
        try { startup.SetEnabled(!Checked); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            MessageBox.Show("Не удалось изменить автозапуск. Проверь права и путь к приложению в настройках Windows.",
                "Destructor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        ReadState();
        base.OnClick(e);
    }
}
