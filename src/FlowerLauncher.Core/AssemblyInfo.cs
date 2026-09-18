using System.Runtime.CompilerServices;

// テストプロジェクトから internal メンバー(Constants等)にアクセスできるようにする
[assembly: InternalsVisibleTo("FlowerLauncher.Core.Tests")]
