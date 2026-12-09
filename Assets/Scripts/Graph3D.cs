using UnityEngine;

public class Graph3D : MonoBehaviour
{
    [Header("Graph Settings")]
    [SerializeField] private float width = .1f;
    [SerializeField] private float height = .05f;
    [SerializeField] private float depth = 0.001f;
    [SerializeField] private Material lineMaterial;

    [Header("References")]
    [SerializeField] private StockData stockData;

    private LineRenderer lineRenderer;
    private GameObject graphContainer;

    public void Initialize(StockData stock)
    {
        stockData = stock;

        // Create line renderer for the graph
        graphContainer = new GameObject($"Graph_{stock.symbol}");
        graphContainer.transform.SetParent(transform, false);

        lineRenderer = graphContainer.AddComponent<LineRenderer>();

        // Create material with unlit shader to show colors properly
        if (lineMaterial != null)
        {
            Material mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = stock.graphColor;
            lineRenderer.material = mat;
        }
        else
        {
            Material mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = stock.graphColor;
            lineRenderer.material = mat;
        }

        lineRenderer.startWidth = 0.001f;
        lineRenderer.endWidth = 0.001f;
        lineRenderer.startColor = stock.graphColor;
        lineRenderer.endColor = stock.graphColor;
        lineRenderer.numCornerVertices = 5;
        lineRenderer.numCapVertices = 5;
        lineRenderer.useWorldSpace = false;

        Debug.Log($"Graph3D initialized for {stock.symbol} with color {stock.graphColor}");
    }

    public void UpdateGraph()
    {
        if (stockData == null || stockData.priceHistory.Count < 2)
            return;

        int pointCount = stockData.priceHistory.Count;
        lineRenderer.positionCount = pointCount;

        // Find min/max for scaling
        float minPrice = float.MaxValue;
        float maxPrice = float.MinValue;

        foreach (float price in stockData.priceHistory)
        {
            if (price < minPrice) minPrice = price;
            if (price > maxPrice) maxPrice = price;
        }

        // Prevent division by zero
        float priceRange = Mathf.Max(maxPrice - minPrice, 1f);

        // Create points for line renderer
        for (int i = 0; i < pointCount; i++)
        {
            float x = (i / (float)(pointCount - 1)) * width - (width / 2f);
            float normalizedPrice = (stockData.priceHistory[i] - minPrice) / priceRange;
            float y = normalizedPrice * height;
            float z = 0f;

            lineRenderer.SetPosition(i, new Vector3(x, y, z));
        }
    }

    public StockData GetStockData()
    {
        return stockData;
    }
}
