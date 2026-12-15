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

    /// <summary>
    /// Multijugador (lo asigna MarketStockNetworkSync): si devuelve false este visor NO simula precios;
    /// los recibe del anfitrión. Así los 4 jugadores ven exactamente la misma bolsa.
    /// </summary>
    public System.Func<bool> SimulationGate;

    /// <summary>Se invoca tras cada tick simulado localmente con los precios nuevos (en orden de <see cref="stocks"/>).</summary>
    public System.Action<float[]> PricesTicked;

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
        if (SimulationGate != null && !SimulationGate())
            return;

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

        if (PricesTicked != null)
        {
            var prices = new float[stocks.Count];
            for (int i = 0; i < stocks.Count; i++)
                prices[i] = stocks[i].currentPrice;
            PricesTicked(prices);
        }
    }

    /// <summary>Aplica un tick de precios recibido por red.</summary>
    public void ApplyRemotePrices(float[] prices)
    {
        if (prices == null) return;
        for (int i = 0; i < stocks.Count && i < prices.Length; i++)
        {
            stocks[i].UpdatePrice(prices[i]);
            OnStockPriceUpdated?.Invoke(stocks[i]);
        }
    }

    /// <summary>
    /// Estado completo para quien entra tarde: por acción [apertura, máximo, mínimo, n, historial(n)].
    /// </summary>
    public float[] BuildSnapshot()
    {
        var data = new List<float>();
        data.Add(stocks.Count);
        foreach (var stock in stocks)
        {
            data.Add(stock.openPrice);
            data.Add(stock.highPrice);
            data.Add(stock.lowPrice);
            data.Add(stock.priceHistory.Count);
            data.AddRange(stock.priceHistory);
        }
        return data.ToArray();
    }

    public void ApplySnapshot(float[] data)
    {
        if (data == null || data.Length == 0) return;

        int p = 0;
        int count = Mathf.Min((int)data[p++], stocks.Count);
        for (int i = 0; i < count; i++)
        {
            if (p + 4 > data.Length) return;
            var stock = stocks[i];
            stock.openPrice = data[p++];
            stock.highPrice = data[p++];
            stock.lowPrice = data[p++];
            int n = (int)data[p++];
            if (n < 0 || p + n > data.Length) return;

            stock.priceHistory.Clear();
            for (int k = 0; k < n; k++)
                stock.priceHistory.Add(data[p++]);

            if (n > 0)
                stock.currentPrice = stock.priceHistory[n - 1];
            stock.changePercent = stock.openPrice != 0f
                ? ((stock.currentPrice - stock.openPrice) / stock.openPrice) * 100f
                : 0f;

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
