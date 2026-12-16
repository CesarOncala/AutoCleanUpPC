using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Hosting;

namespace AutoCleanUpPC;

public class CleanUpWorker : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Executa a primeira limpeza ao iniciar o serviço
        ExecuteDeepCleanUp();

        while (!stoppingToken.IsCancellationRequested)
        {
            // Alterado para rodar a cada 24 horas (evita estresse no SSD e lentidão constante)
            await Task.Delay(TimeSpan.FromDays(1), stoppingToken);

            if (!stoppingToken.IsCancellationRequested)
            {
                ExecuteDeepCleanUp();
            }
        }
    }

    private void ExecuteDeepCleanUp()
    {
        // 1. Busca dinamicamente a pasta Documentos real do usuário logado
        string realDocumentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        // Se o serviço rodar como SYSTEM em background e não achar o caminho, aciona o plano B
        if (string.IsNullOrEmpty(realDocumentsPath) || realDocumentsPath.Contains("systemprofile"))
        {
            // Testa se a sua pasta Documentos está vinculada ao OneDrive, senão usa a local padrão
            string oneDrivePath = @"C:\Users\cesar\OneDrive\Documentos";
            realDocumentsPath = Directory.Exists(oneDrivePath) ? oneDrivePath : @"C:\Users\cesar\Documents";
        }

        string logPath = Path.Combine(realDocumentsPath, "AutoCleanUp_Report.txt");

        string directoryPath = Path.GetDirectoryName(logPath);
        if (!string.IsNullOrEmpty(directoryPath) && !Directory.Exists(directoryPath))
        {
            Directory.CreateDirectory(directoryPath);
        }

        // 2. Se o log da hora anterior existir em Documentos, fecha o Bloco de Notas e deleta
        try
        {
            if (File.Exists(logPath))
            {
                ExecuteSilentProcess("taskkill.exe", "/f /im notepad.exe");
                Thread.Sleep(500);
                File.Delete(logPath);
            }
        }
        catch (Exception) { }

        long totalBytesDeleted = 0;
        int totalFilesDeleted = 0;
        int totalFilesLocked = 0;

        StringBuilder report = new StringBuilder();
        report.AppendLine("==================================================");
        report.AppendLine("   RELATORIO DE FAXINA SUPREMA - DRIVE TIDY C#   ");
        report.AppendLine($"   Executado em: {DateTime.Now}");
        report.AppendLine("==================================================\n");

        // --- [CATEGORIA: SYSTEM & INTERNET] ---

        // Lixeira Dinâmica (Força Bruta)
        try
        {
            var allDrives = DriveInfo.GetDrives();
            int cleanDrivesCount = 0;

            foreach (var drive in allDrives)
            {
                if (drive.IsReady)
                {
                    string driveLetter = drive.Name;
                    string systemRecyclePath = Path.Combine(driveLetter, "$Recycle.Bin");

                    if (Directory.Exists(systemRecyclePath))
                    {
                        ExecuteSilentProcess("cmd.exe", $"/c rd /s /q \"{systemRecyclePath}\"");
                        cleanDrivesCount++;
                    }
                }
            }
            report.AppendLine($"[LIXEIRA] Força bruta aplicada em {cleanDrivesCount} drive(s) ativo(s).");
        }
        catch (Exception ex) { report.AppendLine($"[LIXEIRA] Falha: {ex.Message}"); }

        string appDataLocal = @"C:\Users\cesar\AppData\Local";
        string appDataRoaming = @"C:\Users\cesar\AppData\Roaming";

        // Pastas Temporárias Expandidas
        string[] tempDirectories = new[]
        {
            @"C:\Windows\Temp",
            Path.GetTempPath(),
            @"C:\Users\cesar\Recent",
            @"C:\Windows\SoftwareDistribution\Download",
            @"C:\ProgramData\Microsoft\Windows\WER\ReportArchive",
            @"C:\ProgramData\Microsoft\Windows\WER\ReportQueue",
            @"C:\Windows\Logs\CBS"
        };
        CleanDirectoriesWithMetrics(tempDirectories, ref totalBytesDeleted, ref totalFilesDeleted, ref totalFilesLocked);

        // Cache de Internet (Apenas arquivos temporários comuns)
        List<string> internetDirectories = new List<string> { @"C:\Windows\INetCache" };
        string chromeUserPath = Path.Combine(appDataLocal, "Google", "Chrome", "User Data");
        string edgeUserPath = Path.Combine(appDataLocal, "Microsoft", "Edge", "User Data");

        AppendBrowserCachePaths(chromeUserPath, internetDirectories);
        AppendBrowserCachePaths(edgeUserPath, internetDirectories);

        // Só limpa o cache dos navegadores se eles NÃO estiverem abertos (evita travar abas ativas e corromper imagens)
        bool isBrowserRunning = Process.GetProcessesByName("chrome").Length > 0 || Process.GetProcessesByName("msedge").Length > 0;
        
        if (!isBrowserRunning)
        {
            CleanDirectoriesWithMetrics(internetDirectories.ToArray(), ref totalBytesDeleted, ref totalFilesDeleted, ref totalFilesLocked);
            report.AppendLine("[NAVEGADORES] Cache limpo com sucesso.");
        }
        else
        {
            report.AppendLine("[NAVEGADORES] Ignorado: Chrome ou Edge estão abertos. Cache mantido para evitar lentidão.");
        }

        // --- [CATEGORIA: HARDWARE & APPLICATIONS] ---

        // Cache de Drivers Gráficos (Removido DXCache e GLCache para não quebrar jogos/renderização de hardware)
        string[] hardwareTempDirs = new[]
        {
            @"C:\ProgramData\NVIDIA Corporation\Downloader",
            @"C:\AMD"
        };
        CleanDirectoriesWithMetrics(hardwareTempDirs, ref totalBytesDeleted, ref totalFilesDeleted, ref totalFilesLocked);

        // Cache da Steam
        string[] appDirectories = new[]
        {
            @"C:\Program Files (x86)\Steam\logs",
            @"C:\Program Files (x86)\Steam\htmlcache",
            Path.Combine(appDataLocal, "Steam", "htmlcache"),
            Path.Combine(appDataRoaming, "Macromedia", "Flash Player"),
            Path.Combine(appDataRoaming, "Adobe", "Flash Player")
        };
        CleanDirectoriesWithMetrics(appDirectories, ref totalBytesDeleted, ref totalFilesDeleted, ref totalFilesLocked);

        // DISM e Otimização de Entrega
        report.AppendLine("[DISM] Executando limpeza da pasta WinSxS em background...");
        ExecuteSilentProcess("dism.exe", "/online /cleanup-image /startcomponentcleanup /resetbase");
        ExecuteSilentProcess("cmd.exe", "/c net stop dosvc && del /f /q /s %systemroot%\\SoftwareDistribution\\DeliveryOptimization\\* && net start dosvc");

        // --- [CATEGORIA: VARREDURA POR EXTENSOES ÓRFÃS] ---
        string[] scanRoots = new[] { "C:\\", @"C:\Windows", appDataLocal };
        string[] targetExtensions = new[] { "*.tmp", "*.log", "*.chk", "*.dmp", "*._mp", "*.err" };
        DeleteByExtensionWithMetrics(scanRoots, targetExtensions, ref totalBytesDeleted, ref totalFilesDeleted, ref totalFilesLocked);

        // --- [CONVERSÃO DE MÉTRICAS E ESCRITA DO LOG] ---
        double gbReleased = (double)totalBytesDeleted / (1024 * 1024 * 1024);

        report.AppendLine("--------------------------------------------------");
        report.AppendLine("   RESUMO DA FAXINA");
        report.AppendLine("--------------------------------------------------");
        report.AppendLine($" Arquivos deletados com sucesso: {totalFilesDeleted}");
        report.AppendLine($" Arquivos bloqueados ou em uso: {totalFilesLocked}");
        report.AppendLine($" Espaco total liberado no HD   : {gbReleased:F4} GB ({totalBytesDeleted:N0} bytes)");
        report.AppendLine("--------------------------------------------------");

        try
        {
            File.WriteAllText(logPath, report.ToString());
        }
        catch (Exception) { }
    }

    private void AppendBrowserCachePaths(string basePath, List<string> listToAppend)
    {
        if (!Directory.Exists(basePath)) return;

        try
        {
            foreach (var dir in Directory.GetDirectories(basePath))
            {
                string cachePath = Path.Combine(dir, "Cache");
                
                // Removidos os subdiretórios de 'Code Cache' e 'GPUCache'.
                // Mantê-los evita lentidão na renderização de hardware de imagens e scripts.
                if (Directory.Exists(cachePath)) listToAppend.Add(cachePath);
            }
        }
        catch { }
    }

    private void CleanDirectoriesWithMetrics(string[] paths, ref long totalBytes, ref int deletedCount, ref int lockedCount)
    {
        foreach (var path in paths)
        {
            if (!Directory.Exists(path)) continue;

            try
            {
                DirectoryInfo di = new DirectoryInfo(path);
                foreach (FileInfo file in di.EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    try
                    {
                        long fileSize = file.Length;
                        file.Delete();
                        totalBytes += fileSize;
                        deletedCount++;
                    }
                    catch (IOException) { lockedCount++; }
                    catch (UnauthorizedAccessException) { lockedCount++; }
                }
            }
            catch (Exception) { }
        }
    }

    private void DeleteByExtensionWithMetrics(string[] roots, string[] extensions, ref long totalBytes, ref int deletedCount, ref int lockedCount)
    {
        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;

            foreach (var ext in extensions)
            {
                try
                {
                    DirectoryInfo di = new DirectoryInfo(root);
                    foreach (FileInfo file in di.EnumerateFiles(ext, SearchOption.TopDirectoryOnly))
                    {
                        try
                        {
                            long fileSize = file.Length;
                            file.Delete();
                            totalBytes += fileSize;
                            deletedCount++;
                        }
                        catch (Exception) { lockedCount++; }
                    }
                }
                catch (Exception) { }
            }
        }
    }

    private void ExecuteSilentProcess(string tool, string arguments)
    {
        try
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = tool,
                Arguments = arguments,
                WindowStyle = ProcessWindowStyle.Hidden,
                CreateNoWindow = true,
                UseShellExecute = false
            };

            using (Process proc = Process.Start(startInfo))
            {
                proc?.WaitForExit();
            }
        }
        catch (Exception) { }
    }
}