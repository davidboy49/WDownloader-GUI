namespace Dowloader.App.Services;

public sealed class UiOperationGate
{
    private int _isBusy;

    public bool IsBusy => Volatile.Read(ref _isBusy) == 1;

    public IDisposable? TryEnter()
    {
        return Interlocked.CompareExchange(ref _isBusy, 1, 0) == 0
            ? new Lease(this)
            : null;
    }

    private void Exit()
    {
        Volatile.Write(ref _isBusy, 0);
    }

    private sealed class Lease : IDisposable
    {
        private UiOperationGate? _owner;

        public Lease(UiOperationGate owner)
        {
            _owner = owner;
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref _owner, null)?.Exit();
        }
    }
}
