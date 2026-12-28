namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.ComponentModel;
using System.Runtime.InteropServices;

internal static class Clipboard
{
    private const int MaxAttempts = 10;

    private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(50);

    public static async Task SetTextAsync(string text, CancellationToken cancellationToken)
    {
        for (var i = 1; !TrySetText(text, i == MaxAttempts); i++)
        {
            await Task.Delay(RetryInterval, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool TrySetText(string text, bool isLast)
    {
        if (!NativeMethods.OpenClipboard(IntPtr.Zero))
        {
            return isLast ? throw new Win32Exception() : false;
        }

        try
        {
            if (!NativeMethods.EmptyClipboard())
            {
                throw new Win32Exception();
            }

            SetData(text.Replace('\0', '\uFFFD'));
            return true;
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    private static void SetData(string text)
    {
        var memory = NativeMethods.GlobalAlloc(NativeMethods.Moveable, ((nuint)text.Length + 1) * sizeof(char));
        if (memory == IntPtr.Zero)
        {
            throw new Win32Exception();
        }

        var address = NativeMethods.GlobalLock(memory);
        Marshal.Copy(text.ToCharArray(), 0, address, text.Length);
        Marshal.WriteInt16(address, text.Length * sizeof(char), 0);
        NativeMethods.GlobalUnlock(memory);
        if (NativeMethods.SetClipboardData(NativeMethods.UnicodeText, memory) == IntPtr.Zero)
        {
            var error = Marshal.GetLastPInvokeError();
            NativeMethods.GlobalFree(memory);
            throw new Win32Exception(error);
        }
    }
}
