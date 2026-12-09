using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class StockData
{
    public string symbol;
    public string name;
    public float currentPrice;
    public float openPrice;
    public float highPrice;
    public float lowPrice;
    public float changePercent;
    public Color graphColor;
    public List<float> priceHistory;

    public StockData(string symbol, string name, float startPrice, Color color)
    {
        this.symbol = symbol;
        this.name = name;
        this.currentPrice = startPrice;
        this.openPrice = startPrice;
        this.highPrice = startPrice;
        this.lowPrice = startPrice;
        this.changePercent = 0f;
        this.graphColor = color;
        this.priceHistory = new List<float>();
        priceHistory.Add(startPrice);
    }

    public void UpdatePrice(float newPrice)
    {
        currentPrice = newPrice;

        // Update high/low
        if (newPrice > highPrice) highPrice = newPrice;
        if (newPrice < lowPrice) lowPrice = newPrice;

        // Calculate change percent
        changePercent = ((currentPrice - openPrice) / openPrice) * 100f;

        // Add to history
        priceHistory.Add(newPrice);

        // Keep only last 100 points for performance
        if (priceHistory.Count > 100)
        {
            priceHistory.RemoveAt(0);
        }
    }
}

public class MarketStock : MonoBehaviour
{
    [Header("Market Configuration")]
    [SerializeField] private float updateInterval = 1f; // Update every second
    [SerializeField] private float volatility = 0.02f; // 2% max change per update

    [Header("Stocks")]
    public List<StockData> stocks;

    public System.Action<StockData> OnStockPriceUpdated;

    private float updateTimer;

    void Awake()
    {
        InitializeStocks();
    }

    void InitializeStocks()
    {
        stocks = new List<StockData>
        {
            new StockData("TECH", "TechCorp", 100f, new Color(0.2f, 0.8f, 1f)),      // Blue
            new StockData("GOLD", "GoldMine", 150f, new Color(1f, 0.84f, 0f)),       // Gold
            new StockData("FOOD", "FoodChain", 75f, new Color(0.2f, 1f, 0.2f)),      // Green
            new StockData("ENRG", "EnergyPlus", 120f, new Color(1f, 0.5f, 0f)),      // Orange
            new StockData("HEAL", "HealthCare", 200f, new Color(1f, 0.2f, 0.5f))     // Pink
        };

        Debug.Log($"Market initialized with {stocks.Count} stocks");
    }

    void Update()
    {
        updateTimer += Time.deltaTime;

        if (updateTimer >= updateInterval)
        {
            updateTimer = 0f;
            UpdateAllStockPrices();
        }
    }

    void UpdateAllStockPrices()
    {
        foreach (var stock in stocks)
        {
            // Simulate market movement with random walk
            float change = Random.Range(-volatility, volatility);
            float newPrice = stock.currentPrice * (1f + change);

            // Prevent prices from going too low
            newPrice = Mathf.Max(newPrice, 10f);

            stock.UpdatePrice(newPrice);
            OnStockPriceUpdated?.Invoke(stock);
        }
    }

    public StockData GetStock(string symbol)
    {
        return stocks.Find(s => s.symbol == symbol);
    }

    public List<StockData> GetAllStocks()
    {
        return stocks;
    }
}
