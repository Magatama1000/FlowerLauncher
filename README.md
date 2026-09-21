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

## ビルド

```
dotnet build
```

## ライセンス

MIT License。全文は [`LICENSE`](./LICENSE) を参照してください。依存ライブラリのライセンスは `THIRD-PARTY-NOTICES.md` を参照してください。
