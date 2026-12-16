# AutoCleanUpPC

Serviço do Windows em **.NET 9** (`BackgroundService` + `UseWindowsService`) que faz uma faxina automática no PC ao iniciar e depois a cada 24 horas, e grava um relatório com o espaço liberado.

> 🇺🇸 English version below.

## O que ele limpa

| Categoria | Alvos |
|---|---|
| Sistema | Lixeira de todos os drives, `C:\Windows\Temp`, `%TEMP%`, itens recentes, `SoftwareDistribution\Download`, relatórios do WER, logs do CBS |
| Navegadores | Pasta `Cache` dos perfis do Chrome e do Edge (**só quando os navegadores estão fechados**) |
| Hardware / apps | Instaladores baixados da NVIDIA e da AMD, logs e `htmlcache` da Steam, cache do Flash |
| Windows | `DISM /startcomponentcleanup /resetbase` (WinSxS) e cache do Delivery Optimization |
| Arquivos órfãos | `*.tmp`, `*.log`, `*.chk`, `*.dmp`, `*._mp`, `*.err` na raiz de `C:\`, `C:\Windows` e `%LOCALAPPDATA%` |

No fim, ele grava `AutoCleanUp_Report.txt` na pasta Documentos com a quantidade de arquivos apagados, os arquivos bloqueados e os GB liberados.

## Decisões de projeto

- Roda **uma vez por dia**, e não a cada hora, para não desgastar o SSD nem deixar o PC lento.
- **Não apaga** `Code Cache`, `GPUCache`, `DXCache` nem `GLCache`, porque isso quebraria jogos e a renderização acelerada por hardware.
- Arquivos em uso são contados como bloqueados e pulados, sem derrubar o serviço.

## ⚠️ Atenção

Este é um projeto de **uso pessoal**:
- Alguns caminhos estão fixos para o meu usuário (`C:\Users\cesar\...`). Ajuste em `CleanUpWorker.cs` antes de usar.
- Ele esvazia a lixeira e roda `DISM /resetbase`, que não podem ser desfeitos.
- Ele fecha o Bloco de Notas (`taskkill notepad.exe`) antes de substituir o relatório anterior.

## Como instalar

```powershell
dotnet publish -c Release -o "C:\Oncala Services\AutoCleanUpPC"
```

Em um prompt **como administrador**:

```powershell
sc create "AutoCleanUpPCService" binPath= "\"C:\Oncala Services\AutoCleanUpPC\AutoCleanUpPC.exe\"" start= auto displayname= "Auto CleanUp PC Service"
sc start "AutoCleanUpPCService"
```

Para desinstalar:

```powershell
sc stop "AutoCleanUpPCService"
sc delete "AutoCleanUpPCService"
```

---

## 🇺🇸 English

A **.NET 9 Windows Service** that cleans up the PC on startup and then every 24 hours: Recycle Bin, Windows/user temp folders, Windows Update downloads, WER reports, Chrome/Edge cache (only when the browsers are closed), NVIDIA/AMD installer leftovers, Steam logs, WinSxS (via DISM) and orphan `*.tmp`/`*.log`/`*.dmp` files. It writes a report with the reclaimed space to `Documents\AutoCleanUp_Report.txt`.

**Personal project:** some paths are hardcoded to my user profile, and the Recycle Bin and DISM cleanup cannot be undone. Review `CleanUpWorker.cs` before running it. The install commands are above.
