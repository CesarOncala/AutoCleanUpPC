# AutoCleanUpPC

[![CI](https://github.com/CesarOncala/AutoCleanUpPC/actions/workflows/ci.yml/badge.svg)](https://github.com/CesarOncala/AutoCleanUpPC/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10.0%20LTS-512BD4)
[![License: MIT](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)

Serviço do Windows em **.NET 10** (`BackgroundService` + `AddWindowsService`) que faz uma faxina automática no PC ao iniciar e depois a cada 24 horas (configurável), e grava um relatório com o espaço liberado.

> 🇺🇸 English version below.

## O que ele limpa

| Categoria | Alvos (padrão) | Irreversível? |
|---|---|---|
| `TempFolders` | `%SystemRoot%\Temp`, `%TEMP%`, itens recentes, `SoftwareDistribution\Download`, relatórios do WER, logs do CBS, instaladores da NVIDIA/AMD, logs e `htmlcache` da Steam, cache do Flash | Não |
| `BrowserCache` | Pasta `Cache` de cada perfil do Chrome e do Edge (**só quando os navegadores estão fechados**) | Não |
| `OrphanFiles` | `*.tmp`, `*.log`, `*.chk`, `*.dmp`, `*._mp`, `*.err` na raiz de `%LOCALAPPDATA%` (sem recursão) | Não |
| `RecycleBin` | `$Recycle.Bin` de todos os drives fixos/removíveis | **Sim** |
| `Dism` | `DISM /StartComponentCleanup /ResetBase` (WinSxS) e cache do Delivery Optimization | **Sim** |

No fim, ele grava `AutoCleanUp_Report.txt` (na pasta Documentos, por padrão) com os arquivos apagados, os arquivos bloqueados e o espaço liberado por categoria.

## Padrões de segurança

- **Ações irreversíveis desligadas**: esvaziar a Lixeira e rodar o DISM só acontecem com `AllowIrreversibleActions: true`.
- **Modo `DryRun`**: só mede e gera o relatório; nada é apagado. O `dotnet run` (perfil de launch `Development`) já usa `DryRun: true`.
- **Nada de `*.log` em `C:\` nem em `C:\Windows`**: a varredura de órfãos olha só a raiz de `%LOCALAPPDATA%`. Você pode adicionar outras raízes, mas é por sua conta.
- **Sem usuário fixo no código**: todos os caminhos usam variáveis de ambiente (`%TEMP%`, `%LOCALAPPDATA%`, `%APPDATA%`...). Um caminho com variável que não existe é ignorado, nunca vira “a pasta atual”.
- **Validação na inicialização**: o serviço não sobe se a configuração for inválida (intervalo fora de 1 min–30 dias, padrões amplos demais como `*` ou `*.*`, caminhos relativos, ou limpeza recursiva apontando para a raiz de um drive ou para pastas protegidas como `%SystemRoot%`, `%USERPROFILE%`, `%LOCALAPPDATA%`).
- Só **arquivos** são apagados; as pastas ficam. Junctions e links simbólicos não são seguidos.
- Arquivos em uso são contados como bloqueados e pulados, sem derrubar o serviço. Uma execução com falha é registrada no log e a próxima continua agendada.
- O relatório anterior é substituído de forma atômica (sem matar o Bloco de Notas). Se o arquivo estiver bloqueado, é gravada uma cópia com data e hora no nome.
- **Não apaga** `Code Cache`, `GPUCache`, `DXCache` nem `GLCache`, para não quebrar jogos nem a renderização por hardware.

## ⚠️ Atenção

- Com `AllowIrreversibleActions: true`, a Lixeira (de **todos os usuários**) é esvaziada e o `DISM /ResetBase` impede desinstalar atualizações já substituídas. Não tem volta.
- Por padrão, o serviço roda como **LocalSystem**. Nessa conta, `%TEMP%`, `%LOCALAPPDATA%` e `%APPDATA%` apontam para o perfil do sistema (`C:\Windows\System32\config\systemprofile`), e não para o seu. Para limpar o **seu** perfil, rode o serviço com a sua conta (veja a instalação) ou coloque caminhos absolutos no `appsettings.json`.
- As pastas do Windows (`SoftwareDistribution`, WER, CBS, DISM) exigem privilégios de administrador.
- Rode primeiro com `DryRun: true` e leia o relatório antes de liberar a limpeza de verdade.

## Configuração

Tudo fica na seção `Cleanup` do `appsettings.json`, ao lado do executável. Qualquer valor pode ser sobrescrito por variável de ambiente (`Cleanup__DryRun=true`) ou por linha de comando (`--Cleanup:DryRun=true`).

| Chave | Padrão | Descrição |
|---|---|---|
| `Interval` | `1.00:00:00` (24 h) | Intervalo entre execuções (1 min a 30 dias) |
| `RunOnStart` | `true` | Executa uma limpeza assim que o serviço sobe |
| `DryRun` | `false` | Só mede e gera o relatório; não apaga nada |
| `AllowIrreversibleActions` | `false` | Libera as categorias irreversíveis (`RecycleBin`, `Dism`) |
| `ReportDirectory` | `""` | Pasta do relatório. Vazio = Documentos do usuário; como LocalSystem, `%ProgramData%\AutoCleanUpPC` |
| `ReportFileName` | `AutoCleanUp_Report.txt` | Nome do relatório |
| `TempFolders.Enabled` / `.Paths` | `true` / 14 pastas | Pastas cujos arquivos são todos apagados (com recursão) |
| `BrowserCache.Enabled` | `true` | Liga/desliga o cache dos navegadores |
| `BrowserCache.ProfileRoots` | `User Data` do Chrome e do Edge | Pastas de perfis inspecionadas |
| `BrowserCache.CacheFolderNames` | `["Cache"]` | Subpastas de cache em cada perfil |
| `BrowserCache.ProcessNames` | `["chrome", "msedge"]` | Se algum estiver rodando, a categoria é pulada |
| `BrowserCache.AdditionalPaths` | `%SystemRoot%\INetCache` | Pastas extras com a mesma regra |
| `OrphanFiles.Enabled` / `.Roots` | `true` / `%LOCALAPPDATA%` | Raízes varridas (sem recursão) |
| `OrphanFiles.Patterns` | `*.tmp *.log *.chk *.dmp *._mp *.err` | Padrões de arquivo |
| `RecycleBin.Enabled` | `true` | Também exige `AllowIrreversibleActions` |
| `Dism.Enabled` | `true` | Também exige `AllowIrreversibleActions` |
| `Dism.ResetBase` | `true` | Passa `/ResetBase` ao DISM |
| `Dism.CleanDeliveryOptimization` | `true` | Limpa o cache do Delivery Optimization (para e reinicia o serviço `dosvc`) |

### Modo DryRun

Com `DryRun: true`, todas as categorias (inclusive as irreversíveis) só **medem** o que seria apagado. Nenhum arquivo é removido e nenhum processo é iniciado (o DISM não roda). O relatório e o log deixam claro que foi uma simulação.

```powershell
dotnet run --project src/AutoCleanUpPC            # perfil Development => DryRun
.\AutoCleanUpPC.exe --Cleanup:DryRun=true          # executável publicado
```

## Logs

Com `ILogger`: console quando roda de forma interativa e **Log de Eventos do Windows** (Aplicativo, origem `AutoCleanUpPC`) quando roda como serviço. Cada execução registra o resultado por categoria e um resumo (arquivos, bytes, bloqueados, categorias puladas ou com falha).

## Arquitetura

```mermaid
flowchart LR
    Worker["CleanUpWorker<br/>(PeriodicTimer)"] --> Runner["CleanupRunner<br/>(Enabled / Irreversible / DryRun)"]
    Options["CleanupOptions<br/>(appsettings.json + validator)"] -.-> Runner
    Runner --> Targets{{"ICleanupTarget"}}
    Targets --> T1[TempFoldersTarget]
    Targets --> T2[BrowserCacheTarget]
    Targets --> T3[OrphanFilesTarget]
    Targets --> T4[RecycleBinTarget]
    Targets --> T5[DismTarget]
    T1 & T2 & T3 & T4 & T5 --> Cleaner["FileSystemCleaner<br/>(System.IO.Abstractions)"]
    T2 --> PC[IProcessChecker]
    T5 --> PR[IProcessRunner]
    Runner --> Report[ReportWriter]
```

```
src/AutoCleanUpPC/          serviço (Program, Worker, Runner, Targets, Cleaning, Reporting, Configuration)
tests/AutoCleanUpPC.Tests/  testes xUnit v3 (só mexem em pastas temporárias criadas pelos próprios testes)
```

## Build e testes

Requer o SDK do .NET 10.

```powershell
dotnet build -c Release
dotnet test
```

## Como instalar

```powershell
dotnet publish src/AutoCleanUpPC -c Release -o "C:\Services\AutoCleanUpPC"
```

Revise o `C:\Services\AutoCleanUpPC\appsettings.json` e, em um PowerShell **como administrador**:

```powershell
# Opção 1: New-Service
New-Service -Name "AutoCleanUpPCService" `
    -BinaryPathName '"C:\Services\AutoCleanUpPC\AutoCleanUpPC.exe"' `
    -DisplayName "Auto CleanUp PC Service" -StartupType Automatic
Start-Service AutoCleanUpPCService

# Opção 2: sc.exe (no PowerShell, "sc" sozinho é o alias de Set-Content)
sc.exe create AutoCleanUpPCService binPath= "\"C:\Services\AutoCleanUpPC\AutoCleanUpPC.exe\"" start= auto DisplayName= "Auto CleanUp PC Service"
sc.exe start AutoCleanUpPCService
```

Para rodar com a sua conta (e limpar o seu perfil), passe `-Credential (Get-Credential)` ao `New-Service`, ou rode `sc.exe config AutoCleanUpPCService obj= ".\SeuUsuario" password= "..."`.

Para desinstalar:

```powershell
Stop-Service AutoCleanUpPCService
sc.exe delete AutoCleanUpPCService    # ou Remove-Service AutoCleanUpPCService (PowerShell 6+)
```

## Licença

[MIT](LICENSE) © César Henrique Alves Oncala

---

## 🇺🇸 English

A **.NET 10 Windows Service** (`BackgroundService` + `AddWindowsService`) that cleans up the PC on startup and then every 24 hours (configurable), and writes a report with the reclaimed space.

### What it cleans

| Category | Default targets | Irreversible? |
|---|---|---|
| `TempFolders` | `%SystemRoot%\Temp`, `%TEMP%`, Recent items, `SoftwareDistribution\Download`, WER reports, CBS logs, NVIDIA/AMD installer leftovers, Steam logs and `htmlcache`, Flash cache | No |
| `BrowserCache` | The `Cache` folder of every Chrome and Edge profile (**only while the browsers are closed**) | No |
| `OrphanFiles` | `*.tmp`, `*.log`, `*.chk`, `*.dmp`, `*._mp`, `*.err` at the top level of `%LOCALAPPDATA%` | No |
| `RecycleBin` | `$Recycle.Bin` on every fixed/removable drive | **Yes** |
| `Dism` | `DISM /StartComponentCleanup /ResetBase` (WinSxS) and the Delivery Optimization cache | **Yes** |

The report (`AutoCleanUp_Report.txt`, in Documents by default) lists deleted files, locked files and freed space per category.

### Safety defaults

- **Irreversible actions are off**: emptying the Recycle Bin and running DISM require `AllowIrreversibleActions: true`.
- **`DryRun` mode** only measures and reports. `dotnet run` (the `Development` launch profile) uses `DryRun: true`.
- **No `*.log` deletion in `C:\` or `C:\Windows`**: by default the orphan-file scan only looks at the top level of `%LOCALAPPDATA%`.
- **No hardcoded user**: every path uses environment variables. A path with an unknown variable is skipped, never treated as the current folder.
- **Validated at startup**: the service refuses to start with an invalid config (interval outside 1 min–30 days, overly broad patterns such as `*` or `*.*`, relative paths, or recursive cleanup of a drive root or of a protected folder such as `%SystemRoot%`, `%USERPROFILE%` or `%LOCALAPPDATA%`).
- Only **files** are deleted; folders stay. Junctions and symlinks are never followed.
- Files in use are counted as locked and skipped. A failed run is logged and the next one stays scheduled.
- The previous report is replaced atomically (no more killing Notepad). If it is locked, a timestamped copy is written instead.
- `Code Cache`, `GPUCache`, `DXCache` and `GLCache` are **never** deleted, so games and hardware-accelerated rendering keep working.

### ⚠️ Warnings

- With `AllowIrreversibleActions: true`, the Recycle Bin of **all users** is emptied and `DISM /ResetBase` makes superseded updates impossible to uninstall. There is no undo.
- The service runs as **LocalSystem** by default, so `%TEMP%`, `%LOCALAPPDATA%` and `%APPDATA%` resolve to the system profile, not yours. Run the service under your account, or use absolute paths, to clean your own profile.
- The Windows folders (`SoftwareDistribution`, WER, CBS, DISM) require administrator rights.
- Run with `DryRun: true` first and read the report.

### Configuration

All settings live in the `Cleanup` section of `appsettings.json` next to the executable; the table above lists every key and its default. Any value can be overridden with an environment variable (`Cleanup__DryRun=true`) or on the command line (`--Cleanup:DryRun=true`).

### Logging

`ILogger` writes to the console when run interactively and to the **Windows Event Log** (Application, source `AutoCleanUpPC`) when running as a service, with per-category results and a summary per run.

### Architecture

See the Mermaid diagram above. `CleanUpWorker` schedules runs. `CleanupRunner` applies the Enabled / Irreversible / DryRun gates and runs each `ICleanupTarget` strategy. Targets delete through `FileSystemCleaner` (built on `System.IO.Abstractions`), which measures bytes and counts deleted and locked files. `ReportWriter` writes the report.

### Build, test, install

```powershell
dotnet build -c Release
dotnet test
dotnet publish src/AutoCleanUpPC -c Release -o "C:\Services\AutoCleanUpPC"

# As administrator:
New-Service -Name "AutoCleanUpPCService" -BinaryPathName '"C:\Services\AutoCleanUpPC\AutoCleanUpPC.exe"' `
    -DisplayName "Auto CleanUp PC Service" -StartupType Automatic
Start-Service AutoCleanUpPCService

# Uninstall:
Stop-Service AutoCleanUpPCService
sc.exe delete AutoCleanUpPCService
```

### License

[MIT](LICENSE) © César Henrique Alves Oncala
