# 予定リマインダーの開発環境

## 初回セットアップ

1. Windowsで Visual Studio Installer の **.NET デスクトップ開発**を追加し、個別のコンポーネントで **.NET Framework 4.8 ターゲティング パック**を確認します。CLIだけで開発する場合は、.NET SDK と .NET Framework 4.8 Developer Pack を用意します。 [Microsoftのセットアップ手順](https://learn.microsoft.com/ja-jp/dotnet/framework/install/guide-for-developers)
2. クローンしたリポジトリのルートで、PowerShellから `dotnet --list-sdks` を実行し、SDKが表示されることを確認します。

## ビルドと起動

予定リマインダーが起動中なら、タスクトレイから終了します。リポジトリのルートで実行してください。

```powershell
dotnet restore .\src\MeetingReminder.csproj
dotnet build .\src\MeetingReminder.csproj
dotnet run --project .\src\MeetingReminder.csproj
```

ビルド結果は `src/bin/Debug/net48/` に生成されます。自動チェックは `dotnet run --project .\src\MeetingReminder.csproj -- --self-test` で実行でき、終了コード `0` が成功です。

## Visual Studioでデバッグ

1. Visual Studioで `src/MeetingReminder.csproj` を開き、ビルド構成を **Debug** にします。
2. `src/UI/ReminderWindow.cs` の `TryNotification` の最初の行にカーソルを置き、**F9** でブレークポイントを設定します。
3. **F5** で起動し、アプリの「通知を試す」を押します。停止したらローカル変数を確認し、**F10** で１行ずつ進めます。**Shift+F5** でデバッグを終了できます。
