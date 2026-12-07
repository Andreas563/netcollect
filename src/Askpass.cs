// NETCOLLECT - SSH_ASKPASS helper. Started by ssh.exe only when the program opens an SSH console
// for a switch with a saved login. Decrypts the password (DPAPI, current user) handed over in STP_ASKPASS.
using System;
using System.Security.Cryptography;
using System.Text;

[assembly: System.Reflection.AssemblyTitle("NETCOLLECT askpass")]
[assembly: System.Reflection.AssemblyVersion("3.12.2.0")]

static class Askpass
{
    static int Main(string[] args)
    {
        string blob = Environment.GetEnvironmentVariable("STP_ASKPASS");
        string prompt = args.Length > 0 ? string.Join(" ", args) : "";
        if (string.IsNullOrEmpty(blob)) return 1;
        if (prompt.IndexOf("yes/no", StringComparison.OrdinalIgnoreCase) >= 0) { Console.WriteLine("no"); return 0; }
        try
        {
            byte[] p = ProtectedData.Unprotect(Convert.FromBase64String(blob), Encoding.UTF8.GetBytes("STP-Topology/askpass/v1"), DataProtectionScope.CurrentUser);
            Console.WriteLine(Encoding.UTF8.GetString(p));
            return 0;
        }
        catch { return 1; }
    }
}
