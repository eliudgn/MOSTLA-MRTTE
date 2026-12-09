using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class MarketUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject stockListPanel;
    [SerializeField] private GameObject stockItemPrefab;
    [SerializeField] private TextMeshProUGUI cashText;
    [SerializeField] private TextMeshProUGUI totalValueText;
    [SerializeField] private GameObject tradingPanel;
    [SerializeField] private TextMeshProUGUI tradingStockNameText;
    [SerializeField] private TextMeshProUGUI tradingPriceText;
    [SerializeField] private TextMeshProUGUI tradingHoldingsText;
    [SerializeField] private TextMeshProUGUI quantityText;
    [SerializeField] private Button increaseButton;
    [SerializeField] private Button decreaseButton;
    [SerializeField] private Button buyButton;
    [SerializeField] private Button sellButton;
    [SerializeField] private Button closeButton;

    [Header("References")]
    [SerializeField] private MarketStock marketStock;
    [SerializeField] private MarketPortfolio portfolio;

    private Dictionary<string, GameObject> stockUIItems;
    private StockData selectedStock;
    private int currentQuantity = 1;

    void Start()
    {
        stockUIItems = new Dictionary<string, GameObject>();

        if (tradingPanel == null)
        {
            Debug.LogError("MarketUI: Trading Panel is null!");
        }
        else
        {
            tradingPanel.SetActive(false);
        }

        // Subscribe to events
        if (marketStock != null)
        {
            marketStock.OnStockPriceUpdated += OnStockPriceUpdated;
        }
        else
        {
            Debug.LogError("MarketUI: MarketStock is null! Cannot subscribe to stock updates.");
        }

        if (portfolio != null)
        {
            portfolio.OnPortfolioChanged += UpdatePortfolioDisplay;
        }
        else
        {
            Debug.LogError("MarketUI: Portfolio is null! Cannot subscribe to portfolio changes.");
        }

        // Setup buttons
        if (increaseButton != null)
        {
            increaseButton.onClick.AddListener(OnIncreaseQuantity);
        }
        else
        {
            Debug.LogError("MarketUI: Increase Button is null!");
        }

        if (decreaseButton != null)
        {
            decreaseButton.onClick.AddListener(OnDecreaseQuantity);
        }
        else
        {
            Debug.LogError("MarketUI: Decrease Button is null!");
        }

        if (buyButton != null)
        {
            buyButton.onClick.AddListener(OnBuyClicked);
        }
        else
        {
            Debug.LogError("MarketUI: Buy Button is null!");
        }

        if (sellButton != null)
        {
            sellButton.onClick.AddListener(OnSellClicked);
        }
        else
        {
            Debug.LogError("MarketUI: Sell Button is null!");
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(CloseTradingPanel);
        }
        else
        {
            Debug.LogError("MarketUI: Close Button is null!");
        }

        // Create stock list
        CreateStockList();
        UpdatePortfolioDisplay();
    }

    void CreateStockList()
    {
        if (marketStock == null)
        {
            Debug.LogError("MarketUI: MarketStock is null! Cannot create stock list.");
            return;
        }

        if (stockItemPrefab == null)
        {
            Debug.LogError("MarketUI: Stock Item Prefab is null! Cannot create stock list.");
            return;
        }

        if (stockListPanel == null)
        {
            Debug.LogError("MarketUI: Stock List Panel is null! Cannot create stock list.");
            return;
        }

        List<StockData> stocks = marketStock.GetAllStocks();
        Debug.Log($"MarketUI: Creating stock list with {stocks.Count} stocks");

        foreach (var stock in stocks)
        {
            CreateStockItem(stock);
        }

        Debug.Log($"MarketUI: Created {stockUIItems.Count} stock items");
    }

    void CreateStockItem(StockData stock)
    {
        if (stockItemPrefab == null)
        {
            Debug.LogError("Stock item prefab not assigned!");
            return;
        }

        GameObject item = Instantiate(stockItemPrefab, stockListPanel.transform);
        item.name = $"StockItem_{stock.symbol}";

        // Get components
        TextMeshProUGUI[] texts = item.GetComponentsInChildren<TextMeshProUGUI>();
        if (texts.Length >= 3)
        {
            texts[0].text = stock.symbol;
            texts[1].text = $"${stock.currentPrice:F2}";
            texts[2].text = $"{stock.changePercent:F2}%";
            texts[2].color = stock.changePercent >= 0 ? Color.green : Color.red;
        }

        // Add button click
        Button button = item.GetComponent<Button>();
        if (button != null)
        {
            button.onClick.AddListener(() => OpenTradingPanel(stock));
        }

        stockUIItems[stock.symbol] = item;
    }

    void OnStockPriceUpdated(StockData stock)
    {
        if (stockUIItems.ContainsKey(stock.symbol))
        {
            GameObject item = stockUIItems[stock.symbol];
            TextMeshProUGUI[] texts = item.GetComponentsInChildren<TextMeshProUGUI>();

            if (texts.Length >= 3)
            {
                texts[1].text = $"${stock.currentPrice:F2}";
                texts[2].text = $"{stock.changePercent:F2}%";
                texts[2].color = stock.changePercent >= 0 ? Color.green : Color.red;
            }
        }

        // Update trading panel if this stock is selected
        if (selectedStock != null && selectedStock.symbol == stock.symbol)
        {
            UpdateTradingPanel();
        }
    }

    void UpdatePortfolioDisplay()
    {
        if (portfolio == null)
        {
            Debug.LogWarning("MarketUI: Portfolio is null, cannot update display");
            return;
        }

        if (cashText != null)
        {
            cashText.text = $"Cash: ${portfolio.GetCash():F2}";
        }
        else
        {
            Debug.LogWarning("MarketUI: cashText is null");
        }

        if (totalValueText != null)
        {
            totalValueText.text = $"Total: ${portfolio.GetTotalValue():F2}";
        }
        else
        {
            Debug.LogWarning("MarketUI: totalValueText is null");
        }

        // Update holdings in trading panel if open
        if (selectedStock != null)
        {
            UpdateTradingPanel();
        }
    }

    void OpenTradingPanel(StockData stock)
    {
        selectedStock = stock;
        currentQuantity = 1;
        tradingPanel.SetActive(true);
        UpdateTradingPanel();
    }

    void UpdateTradingPanel()
    {
        if (selectedStock == null) return;

        if (tradingStockNameText != null)
        {
            tradingStockNameText.text = $"{selectedStock.name} ({selectedStock.symbol})";
        }

        if (tradingPriceText != null)
        {
            tradingPriceText.text = $"Price: ${selectedStock.currentPrice:F2}";
        }

        if (tradingHoldingsText != null && portfolio != null)
        {
            tradingHoldingsText.text = $"Holdings: {portfolio.GetHoldings(selectedStock.symbol)} shares";
        }

        if (quantityText != null)
        {
            quantityText.text = currentQuantity.ToString();
        }
    }

    void OnIncreaseQuantity()
    {
        currentQuantity++;
        if (currentQuantity > 1000) currentQuantity = 1000; // Max limit
        UpdateTradingPanel();
    }

    void OnDecreaseQuantity()
    {
        currentQuantity--;
        if (currentQuantity < 1) currentQuantity = 1; // Min limit
        UpdateTradingPanel();
    }

    void OnBuyClicked()
    {
        if (selectedStock == null) return;

        if (currentQuantity > 0)
        {
            if (portfolio.TryBuyStock(selectedStock.symbol, currentQuantity))
            {
                Debug.Log($"Successfully bought {currentQuantity} shares");
                currentQuantity = 1;
                UpdateTradingPanel();
            }
        }
    }

    void OnSellClicked()
    {
        if (selectedStock == null) return;

        if (currentQuantity > 0)
        {
            if (portfolio.TrySellStock(selectedStock.symbol, currentQuantity))
            {
                Debug.Log($"Successfully sold {currentQuantity} shares");
                currentQuantity = 1;
                UpdateTradingPanel();
            }
        }
    }

    void CloseTradingPanel()
    {
        tradingPanel.SetActive(false);
        selectedStock = null;
        currentQuantity = 1;
    }

    void OnDestroy()
    {
        if (marketStock != null)
        {
            marketStock.OnStockPriceUpdated -= OnStockPriceUpdated;
        }

        if (portfolio != null)
        {
            portfolio.OnPortfolioChanged -= UpdatePortfolioDisplay;
        }
    }
}
