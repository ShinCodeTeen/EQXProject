using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using EQX.InOut;

internal static class Program
{
    private const int PollIntervalMilliseconds = 100;

    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        int exitCode = 0;
        try
        {
            return exitCode;
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Error.WriteLine($"\n[LỖI NGHIÊM TRỌNG] {ex.Message}");
            Console.Error.WriteLine(ex.StackTrace);
            Console.ResetColor();
            exitCode = 99;
            return exitCode;
        }
        finally
        {
            if (!Console.IsInputRedirected)
            {
                Console.WriteLine();
                Console.ForegroundColor = ConsoleColor.DarkCyan;
                Console.WriteLine($"[Chương trình kết thúc - Mã thoát: {exitCode}] Nhấn phím bất kỳ để đóng cửa sổ...");
                Console.ResetColor();
                try { Console.ReadKey(true); } catch { }
            }
        }
    }

    private static void PrintUsage()
    {
        Console.WriteLine("EQX WMX I/O read-only test");
        Console.WriteLine();
        Console.WriteLine("Usage:");
        Console.WriteLine("  EQX.InOut.WmxIo.ConsoleTest.exe");
        Console.WriteLine("  EQX.InOut.WmxIo.ConsoleTest.exe --hide-spares");
        Console.WriteLine("  EQX.InOut.WmxIo.ConsoleTest.exe --runtime=\"C:\\Program Files\\SoftServo\\WMX3\"");
        Console.WriteLine();
        Console.WriteLine("Thêm cờ --hide-spares hoặc --active-only để ẩn các pin SPARE không hoạt động ở lần quét đầu.");
    }

    private static bool ValidateDllIntegrity(string runtimePath)
    {
        string appDir = AppDomain.CurrentDomain.BaseDirectory;
        string systemLibDir = Path.Combine(runtimePath, "Lib");
        if (!Directory.Exists(systemLibDir))
        {
            systemLibDir = runtimePath;
        }

        bool systemExists = Directory.Exists(systemLibDir);

        Console.WriteLine("================================================================================");
        Console.WriteLine("KIỂM TRA TÍNH TOÀN VẸN VÀ PHIÊN BẢN WMX DLL (SHA-256):");
        Console.WriteLine($"  - Process:          {(Environment.Is64BitProcess ? "x64" : "x86")}");
        Console.WriteLine($"  - .NET Runtime:     {Environment.Version}");
        Console.WriteLine($"  - Output Directory: {appDir}");
        Console.WriteLine($"  - WMX System Lib:   {(systemExists ? systemLibDir : "(Không phát hiện WMX trên máy này)")}");
        Console.WriteLine();

        string[] dllsToCheck = ["WMX3Api_CLRLib.dll", "IMDll.dll", "IOApi_CLRLib.dll"];
        bool hasMismatch = false;

        foreach (string dllName in dllsToCheck)
        {
            string appDllPath = Path.Combine(appDir, dllName);
            string systemDllPath = Path.Combine(systemLibDir, dllName);

            string? appHash = ComputeFileSha256(appDllPath);
            string appVersion = GetFileVersion(appDllPath);

            if (appHash is null)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"  [-] {dllName,-20}: Không tìm thấy trong thư mục output!");
                Console.ResetColor();
                hasMismatch = true;
                continue;
            }

            if (!systemExists)
            {
                Console.WriteLine($"  [?] {dllName,-20}: v{appVersion}, SHA-256 = {appHash[..16]}... (Chỉ có bản local)");
                continue;
            }

            if (!File.Exists(systemDllPath))
            {
                hasMismatch = true;
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"  [-] {dllName,-20}: WMX Runtime không có file này tại {systemLibDir}");
                Console.ResetColor();
                continue;
            }

            string? systemHash = ComputeFileSha256(systemDllPath);
            string systemVersion = GetFileVersion(systemDllPath);
            if (string.Equals(appHash, systemHash, StringComparison.OrdinalIgnoreCase))
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"  [MATCH]    {dllName,-20}: v{appVersion}, {appHash[..16]}...");
                Console.ResetColor();
            }
            else
            {
                hasMismatch = true;
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"  [MISMATCH] {dllName,-20}: PHIÊN BẢN KHÔNG KHỚP!");
                Console.WriteLine($"    -> Output: v{appVersion}, {appHash}");
                Console.WriteLine($"    -> System: v{systemVersion}, {systemHash}");
                Console.ResetColor();
            }
        }

        if (hasMismatch)
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("  [CẢNH BÁO] SHA-256 của DLL trong Output KHÔNG KHỚP với WMX Runtime trên máy!");
            Console.WriteLine("             Điều này là nguyên nhân chính dẫn đến WMX error 257 (IM Error).");
            Console.WriteLine("             Hãy copy đè các DLL từ C:\\Program Files\\SoftServo\\WMX3\\Lib vào");
            Console.WriteLine("             thư mục chạy ứng dụng để khắc phục.");
            Console.WriteLine("             Chương trình dừng trước CreateDevice để tránh nạp lẫn phiên bản WMX.");
            Console.ResetColor();
        }

        Console.WriteLine("================================================================================");
        return !hasMismatch;
    }

    private static string GetFileVersion(string filePath)
    {
        if (!File.Exists(filePath))
            return "không xác định";

        try
        {
            return FileVersionInfo.GetVersionInfo(filePath).FileVersion ?? "không xác định";
        }
        catch
        {
            return "không xác định";
        }
    }

    private static string? ComputeFileSha256(string filePath)
    {
        if (!File.Exists(filePath))
            return null;

        try
        {
            using var sha = SHA256.Create();
            using var stream = File.OpenRead(filePath);
            byte[] hash = sha.ComputeHash(stream);
            return Convert.ToHexString(hash);
        }
        catch
        {
            return null;
        }
    }
}
