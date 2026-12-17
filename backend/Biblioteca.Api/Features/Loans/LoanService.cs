namespace Biblioteca.Api.Features.Loans;

/// <summary>
/// Uma gravação por vez em tudo que mexe com "quantos exemplares sobram".
/// Sem isso, dois cliques juntos emprestariam o mesmo último exemplar.
/// </summary>
public sealed class LoanService(TimeProvider clock)
{
    private readonly SemaphoreSlim _writes = new(1, 1);

    public DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    public async Task<T> Locked<T>(Func<Task<T>> write)
    {
        await _writes.WaitAsync();
        try
        {
            return await write();
        }
        finally
        {
            _writes.Release();
        }
    }
}
