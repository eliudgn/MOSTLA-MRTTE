using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class Portfolio
{
    public float cash;
    public Dictionary<string, int> holdings; // symbol -> quantity

    public Portfolio(float startingCash)
    {
        cash = startingCash;
        holdings = new Dictionary<string, int>();
    }

    public bool CanBuy(string symbol, int quantity, float pricePerShare)
    {
        float totalCost = quantity * pricePerShare;
        return cash >= totalCost;
    }

    public void Buy(string symbol, int quantity, float pricePerShare)
    {
        float totalCost = quantity * pricePerShare;
        cash -= totalCost;

        if (holdings.ContainsKey(symbol))
        {
            holdings[symbol] += quantity;
        }
        else
        {
            holdings[symbol] = quantity;
        }
    }

    public bool CanSell(string symbol, int quantity)
    {
        return holdings.ContainsKey(symbol) && holdings[symbol] >= quantity;
    }

    public void Sell(string symbol, int quantity, float pricePerShare)
    {
        float totalValue = quantity * pricePerShare;
        cash += totalValue;

        holdings[symbol] -= quantity;

        if (holdings[symbol] <= 0)
        {
            holdings.Remove(symbol);
        }
    }

    public int GetHoldings(string symbol)
    {
        return holdings.ContainsKey(symbol) ? holdings[symbol] : 0;
    }

    public float GetTotalValue(List<StockData> stocks)
    {
        float total = cash;

        foreach (var holding in holdings)
        {
            StockData stock = stocks.Find(s => s.symbol == holding.Key);
            if (stock != null)
            {
                total += holding.Value * stock.currentPrice;
            }
        }

        return total;
    }
}

public class MarketPortfolio : MonoBehaviour
{
    [Header("Portfolio Settings")]
    [SerializeField] private float startingCash = 10000f;

    [Header("References")]
    [SerializeField] private MarketStock marketStock;

    private Portfolio portfolio;

    public System.Action OnPortfolioChanged;

    void Start()
    {
        portfolio = new Portfolio(startingCash);
        Debug.Log($"Portfolio initialized with ${startingCash:F2}");
    }

    public bool TryBuyStock(string symbol, int quantity)
    {
        StockData stock = marketStock.GetStock(symbol);
        if (stock == null)
        {
            Debug.LogWarning($"Stock {symbol} not found");
            return false;
        }

        if (!portfolio.CanBuy(symbol, quantity, stock.currentPrice))
        {
            Debug.LogWarning($"Not enough cash to buy {quantity} shares of {symbol}");
            return false;
        }

        portfolio.Buy(symbol, quantity, stock.currentPrice);
        Debug.Log($"Bought {quantity} shares of {symbol} at ${stock.currentPrice:F2}");
        OnPortfolioChanged?.Invoke();
        return true;
    }

    public bool TrySellStock(string symbol, int quantity)
    {
        StockData stock = marketStock.GetStock(symbol);
        if (stock == null)
        {
            Debug.LogWarning($"Stock {symbol} not found");
            return false;
        }

        if (!portfolio.CanSell(symbol, quantity))
        {
            Debug.LogWarning($"Not enough shares of {symbol} to sell");
            return false;
        }

        portfolio.Sell(symbol, quantity, stock.currentPrice);
        Debug.Log($"Sold {quantity} shares of {symbol} at ${stock.currentPrice:F2}");
        OnPortfolioChanged?.Invoke();
        return true;
    }

    public float GetCash()
    {
        return portfolio.cash;
    }

    public float GetTotalValue()
    {
        return portfolio.GetTotalValue(marketStock.GetAllStocks());
    }

    public int GetHoldings(string symbol)
    {
        return portfolio.GetHoldings(symbol);
    }

    public Dictionary<string, int> GetAllHoldings()
    {
        return portfolio.holdings;
    }
}
