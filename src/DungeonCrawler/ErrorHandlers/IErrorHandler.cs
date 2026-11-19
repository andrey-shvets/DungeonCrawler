namespace DungeonCrawler.ErrorHandlers;

public interface IErrorHandler
{
    void Handle(Uri url, Exception exception);
}
