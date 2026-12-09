using UnityEngine;
using System.Collections.Generic;

public class GraphManager : MonoBehaviour
{
    [Header("Graph Settings")]
    [SerializeField] private GameObject graph3DPrefab;
    [SerializeField] private float graphSpacing = .04f;
    [SerializeField] private Material graphLineMaterial;

    [Header("References")]
    [SerializeField] private MarketStock marketStock;

    private List<Graph3D> graphs;

    void Start()
    {
        graphs = new List<Graph3D>();

        if (marketStock != null)
        {
            marketStock.OnStockPriceUpdated += OnStockPriceUpdated;
            CreateGraphs();
        }
    }

    void CreateGraphs()
    {
        List<StockData> stocks = marketStock.GetAllStocks();

        Debug.Log($"Creating {stocks.Count} graphs with spacing {graphSpacing}");

        for (int i = 0; i < stocks.Count; i++)
        {
            // Create graph container
            GameObject graphObj = new GameObject($"Graph_{stocks[i].symbol}");
            graphObj.transform.SetParent(transform);

            // Position relative to parent
            graphObj.transform.localPosition = new Vector3(i * graphSpacing, 0, 0);

            // Add Graph3D component
            Graph3D graph = graphObj.AddComponent<Graph3D>();
            graph.Initialize(stocks[i]);

            graphs.Add(graph);

            // Create label
            CreateLabel(stocks[i], graphObj.transform);

            Debug.Log($"✅ Created graph {i + 1}: {stocks[i].symbol} at local position {graphObj.transform.localPosition}");
        }
    }

    void CreateLabel(StockData stock, Transform parent)
    {
        GameObject labelObj = new GameObject($"Label_{stock.symbol}");
        labelObj.transform.SetParent(parent, false);

        // 🔥 POSICIÓN MÁS ARRIBA PARA QUE NO SE ENCIME
        labelObj.transform.localPosition = new Vector3(0, 0.1f, 0);

        // 🔥 BILLBOARD (MIRA A LA CÁMARA EN VR)
        labelObj.AddComponent<LookAtCamera>();

        // 🎯 CANVAS
        Canvas canvas = labelObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        RectTransform canvasRect = labelObj.GetComponent<RectTransform>();

        // 🔥 TAMAÑO BASE
        canvasRect.sizeDelta = new Vector2(200, 50);

        // 🔥 ESCALA REAL PARA VR (ANTES estaba GIGANTE)
        canvasRect.localScale = new Vector3(0.001f, 0.001f, 0.001f);

        // 🎯 TEXTO
        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(labelObj.transform, false);

        TMPro.TextMeshProUGUI text = textObj.AddComponent<TMPro.TextMeshProUGUI>();
        text.text = $"{stock.symbol}\n{stock.name}";
        text.fontSize = 20;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.color = stock.graphColor;
        text.fontStyle = TMPro.FontStyles.Bold;

        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
    }

    void OnStockPriceUpdated(StockData stock)
    {
        // Find and update corresponding graph
        Graph3D graph = graphs.Find(g => g.GetStockData().symbol == stock.symbol);
        if (graph != null)
        {
            graph.UpdateGraph();
        }
    }

    void OnDestroy()
    {
        if (marketStock != null)
        {
            marketStock.OnStockPriceUpdated -= OnStockPriceUpdated;
        }
    }
}
