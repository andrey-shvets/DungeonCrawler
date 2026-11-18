using BenchmarkDotNet.Attributes;

namespace DungeonCrawler.Benchmarks;

[MemoryDiagnoser]
public class CrawlerBenchmarks
{
    [Benchmark]
    public Crawler CreateCrawler() => new Crawler();
}
