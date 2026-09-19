using System.Windows.Forms.Automation;

namespace Podepisovac;

public static class Oznameni
{
    public static void Oznamit(Control control, string text)
    {
        try
        {
            control.AccessibilityObject.RaiseAutomationNotification(
                AutomationNotificationKind.Other,
                AutomationNotificationProcessing.ImportantMostRecent,
                text);
        }
        catch
        {
            // oznámení pro čtečku obrazovky je jen doplňkové, nesmí shodit aplikaci
        }
    }
}
