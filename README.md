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

初回のみ、`vpk` CLIをインストールしておく。

```
dotnet tool install -g vpk
```

フレームワーク依存でビルドし、`vpk pack`でインストーラー・アップデートパッケージ・
セルフアップデート対応のポータブル版を生成する。`--framework`で.NETランタイムを
bootstrapping対象に指定しているので、未インストール環境でも自動導入される。

```
dotnet publish src/FlowerLauncher/FlowerLauncher.csproj -c Release -r win-x64 --no-self-contained -o publish

vpk pack `
  --packId FlowerLauncher `
  --packVersion <バージョン番号> `
  --packDir publish `
  --mainExe FlowerLauncher.exe `
  --framework net10.0-x64-desktop
```

生成物は `Releases` フォルダに出力される(インストーラー・ポータブル版・アップデート用パッケージ一式)。
GitHub Releasesへのアップロードには `vpk upload github` が利用できる。

## ライセンス

MIT License。全文は [`LICENSE`](./LICENSE) を参照してください。依存ライブラリのライセンスは `THIRD-PARTY-NOTICES.md` を参照してください。
