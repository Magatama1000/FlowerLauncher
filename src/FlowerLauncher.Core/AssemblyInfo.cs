using System.Runtime.CompilerServices;

// テストプロジェクトから internal メンバー(Constants等)にアクセスできるようにする
[assembly: InternalsVisibleTo("FlowerLauncher.Core.Tests")]

// UIプロジェクト(WPF)から、黒背景ウィンドウ実装等でNative層(Constants/User32)に
// アクセスする必要があるため許可する
[assembly: InternalsVisibleTo("FlowerLauncher")]
