# Flower Launcher

古いPCゲーム向けに、ゲームのクライアント領域解像度を変更せず(引き伸ばしせず)ボーダーレス化するWindows用ランチャーです。

排他的フルスクリーンを使用する古いタイトル(D3D9世代など)で、汎用のボーダーレス化ツールでは
クリック判定ズレやアスペクト比崩れが起きるケースに対応することを目的としています。

## 主な機能

- ゲーム起動後、ウィンドウモードへの遷移を検知してボーダーレス化
- 必要に応じて対象ディスプレイの解像度をクライアント領域に近いモードへ変更(黒枠最小化)
- 引き伸ばしなしの中央配置+黒枠でのボーダーレス表示
- 起動後もウィンドウ/ボーダーレスをその場で切り替え可能

## 開発環境

- .NET 10 (WPF)
- UIライブラリ: [MaterialDesignInXamlToolkit](https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit) (MIT License、WPF)
- インストーラー/自動アップデート: [Velopack](https://github.com/velopack/velopack) (MIT License)

## ビルド

```
dotnet build
```

## リリースパッケージの作成(Velopack)

`vpk` CLIは、プロジェクトが参照している`Velopack`パッケージと**同じバージョン**を使うこと
(バージョンが食い違うと互換性の警告が出る)。`dnx`コマンドでバージョンを指定して都度実行すれば、
グローバルインストールしたCLIのバージョンを個別に管理する必要がなくなる。

Velopack を更新するときは、両方の `.csproj` とリリースワークフローの `VPK_VERSION`、以下のコマンド例を同じ安定版にそろえます。

```
dnx vpk --version 1.2.161 --help
```

フレームワーク依存でビルドし、`vpk pack`でインストーラー・アップデートパッケージ・
セルフアップデート対応のポータブル版を生成する。`--framework`で.NETランタイムを
bootstrapping対象に指定しているので、未インストール環境でも自動導入される。

2回目以降のリリースでは、`vpk pack`の前に直前の最新リリースを`vpk download`しておくと、
アップデートが差分(デルタ)パッケージになり、ユーザーのダウンロード量を抑えられる。

```
dotnet publish src/FlowerLauncher/FlowerLauncher.csproj -c Release -r win-x64 --no-self-contained -o publish

# 初回リリースはダウンロード対象がないため省略可
dnx vpk --version 1.2.161 download github --repoUrl https://github.com/<owner>/<repo>

dnx vpk --version 1.2.161 pack `
  --packId FlowerLauncher `
  --packVersion <バージョン番号> `
  --packDir publish `
  --mainExe FlowerLauncher.exe `
  --runtime win-x64 `
  --framework net10.0-x64-desktop
```

生成物は `Releases` フォルダに出力される(インストーラー・ポータブル版・アップデート用パッケージ一式)。
GitHub Releasesへのアップロードには `vpk upload github` が利用できる(`--token`にPATが必要)。

`v1.2.3`のようなタグをpushすると、`.github/workflows/release.yml`が上記一連の処理を
自動実行し、GitHub Releasesへ公開する。

## 設定ファイルの保存先

`settings.json`はVelopackの`RootAppDir`(インストール版は`current`フォルダの1つ上、
ポータブル版はポータブルフォルダ自身)に保存される。`current`フォルダはアップデートのたびに
丸ごと入れ替わるため、そこに設定を置かないことでアップデート後も設定が保持される。

## ライセンス

MIT License。全文は [`LICENSE`](./LICENSE) を参照してください。依存ライブラリのライセンスは `THIRD-PARTY-NOTICES.md` を参照してください。
