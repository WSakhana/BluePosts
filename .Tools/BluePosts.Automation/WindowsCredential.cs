using System.Runtime.InteropServices;

namespace BluePosts.Automation;

/// <summary>
/// Reads a token saved with "cmdkey /generic". It lets the collector use a token limited to this one repository
/// instead of the GitHub CLI session, which can do much more.
/// </summary>
internal static class WindowsCredential
{
    private const int GenericCredential = 1;

    /// <returns>Null when no such credential exists.</returns>
    public static string? Read(string target)
    {
        if (!OperatingSystem.IsWindows() || !CredRead(target, GenericCredential, 0, out var pointer))
        {
            return null;
        }

        try
        {
            var credential = Marshal.PtrToStructure<Credential>(pointer);
            var secret = Marshal.PtrToStringUni(credential.CredentialBlob, credential.CredentialBlobSize / sizeof(char));
            return string.IsNullOrWhiteSpace(secret) ? null : secret.Trim();
        }
        finally
        {
            CredFree(pointer);
        }
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(string target, int type, int flags, out IntPtr credential);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct Credential
    {
        public int Flags;
        public int Type;
        public IntPtr TargetName;
        public IntPtr Comment;
        public long LastWritten;
        public int CredentialBlobSize;
        public IntPtr CredentialBlob;
        public int Persist;
        public int AttributeCount;
        public IntPtr Attributes;
        public IntPtr TargetAlias;
        public IntPtr UserName;
    }
}
