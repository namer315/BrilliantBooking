namespace Data.Services;

public sealed class NHibernateSessionScope : IDisposable
{
    public void Dispose()
    {
        NHibernateRepository.CloseSession();
    }
}
