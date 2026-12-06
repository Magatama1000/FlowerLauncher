namespace FlowerLauncher.Core;

/// <summary>
/// UIスレッドへのコールバック実行を、特定のUIフレームワーク(WinForms/WPF)に依存せず行うための
/// 薄いラッパー。SynchronizationContextベースで、遅延実行・繰り返し実行に対応する。
///
/// WinForms版ではSystem.Windows.Forms.Timerを直接使っていたが、WPF移行に伴い
/// Coreプロジェクトを特定UIフレームワークから独立させるため、この抽象を導入した。
/// </summary>
public sealed class UiScheduler
{
    private readonly SynchronizationContext _context;

    public UiScheduler(SynchronizationContext context)
    {
        _context = context;
    }

    /// <summary>指定時間後にUIスレッドでactionを実行する。戻り値をDisposeするとキャンセルできる。</summary>
    public IDisposable ScheduleDelayed(TimeSpan delay, Action action)
    {
        var cts = new CancellationTokenSource();
        var token = cts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delay, token);
            }
            catch (TaskCanceledException)
            {
                return;
            }

            if (!token.IsCancellationRequested)
            {
                _context.Post(_ =>
                {
                    if (!token.IsCancellationRequested)
                    {
                        action();
                    }
                }, null);
            }
        }, token);

        return new ScheduledAction(cts);
    }

    /// <summary>一定間隔でUIスレッド上でactionを実行し続けるリピートタイマーを開始する。</summary>
    public IDisposable StartRepeating(TimeSpan interval, Action action)
    {
        return new Timer(_ => _context.Post(_ => action(), null), null, interval, interval);
    }

    /// <summary>UIスレッドでactionを実行する(即時)。</summary>
    public void Post(Action action) => _context.Post(_ => action(), null);

    private sealed class ScheduledAction(CancellationTokenSource cancellation) : IDisposable
    {
        public void Dispose()
        {
            if (!cancellation.IsCancellationRequested)
            {
                cancellation.Cancel();
                cancellation.Dispose();
            }
        }
    }
}
