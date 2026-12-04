# Reminder の配布

## 配布用ZIPを作る

リポジトリのルートで、PowerShellから実行します。

```powershell
dotnet build .\src\Reminder.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'Release ビルドに失敗しました。' }

$release = '.\src\bin\Release\net48'
$files = @("$release\Reminder.exe", "$release\Reminder.exe.config")
New-Item -ItemType Directory -Force -Path .\artifacts | Out-Null
Compress-Archive -LiteralPath $files -DestinationPath .\artifacts\Reminder.zip -Force
```

`artifacts/Reminder.zip` を渡します。GitHubで公開する場合は、リポジトリの **Releases** にZIPを添付します。 [GitHubのリリース手順](https://docs.github.com/ja/repositories/releasing-projects-on-github/managing-releases-in-a-repository)

## 受け取った人が起動する

.NET Framework 4.8 または 4.8.1 が入ったWindowsでZIPを展開し、`Reminder.exe` を開きます。 [Microsoftの .NET Framework インストール案内](https://learn.microsoft.com/ja-jp/dotnet/framework/install/on-windows-and-server)

更新時は旧版をタスクトレイから終了します。自動起動を使っている場合は、新版を開いて設定を保存します。
