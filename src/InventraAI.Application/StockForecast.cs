using InventraAI.Contracts;

namespace InventraAI.Application;

public static class StockForecast
{
    public static ForecastDto Estimate(int stock, int minimum, long recentSales, long priorSales, int horizon, int demandChange)
    {
        var daily = (0.7m * recentSales + 0.3m * priorSales) / 30 * (100 + demandChange) / 100;
        var expected = decimal.Round(daily * horizon, 2, MidpointRounding.AwayFromZero);
        var replenishment = Math.Max(0, decimal.Ceiling(daily * horizon) + minimum - stock);
        return new ForecastDto(horizon, stock, recentSales, priorSales, expected,
            daily > 0 ? (int?)Math.Min(int.MaxValue, decimal.Ceiling(stock / daily)) : null,
            (long)replenishment, recentSales > 0 || priorSales > 0);
    }
}
