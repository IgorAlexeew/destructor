using System.IO.Pipes;
using System.Security.Principal;
using System.Text;

namespace Destructor.Windows;

// Browser callbacks may launch a second process. Only this Windows user can send the activation.
internal static class Activation
{
    public static string Name { get; } = $"Destructor.{WindowsIdentity.GetCurrent().User!.Value}";

    public static bool Valid(string input) => input == "" || input.Length <= 8192 &&
        input.StartsWith(SignIn.Callback + "?", StringComparison.Ordinal) && input.All(c => c >= ' ' && c <= '~');

    public static void Forward(string value)
    {
        using var pipe = new NamedPipeClientStream(".", Name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
        pipe.Connect(5000);
        pipe.Write(Encoding.ASCII.GetBytes(value));
    }

    public static async Task ListenAsync(PanelWindow window, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                string value;
                using (var pipe = new NamedPipeServerStream(Name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly))
                {
                    await pipe.WaitForConnectionAsync(stop);
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
                    timeout.CancelAfter(TimeSpan.FromSeconds(3));
                    var buffer = new byte[8193];
                    var length = await pipe.ReadAtLeastAsync(buffer, buffer.Length, false, timeout.Token);
                    value = Encoding.ASCII.GetString(buffer, 0, length);
                }

                if (Valid(value) && !window.IsDisposed)
                    await window.ReceiveAsync(value);
            }
            catch (OperationCanceledException) { }
            catch (IOException) { }
        }
    }
}
