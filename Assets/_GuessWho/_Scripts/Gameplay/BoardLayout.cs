using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace GuessWho
{
    /// <summary>
    /// Fits the uGUI card grid into the free area that the UI Toolkit layout leaves for it
    /// (the "spacer" element): picks the column count that gives the biggest cards and scales the grid.
    /// </summary>
    public class BoardLayout : IStartable, ILateTickable
    {
        private const string BoardAreaName = "spacer";
        private const float AreaPadding = 32f;   // in UI Toolkit (panel) units
        private const float MaxScale = 1.8f;

        private readonly CardButton[] _cards;
        private readonly UIDocument _document;

        private RectTransform _board;
        private RectTransform _canvasRect;
        private GridLayoutGroup _grid;
        private Vector2 _baseCell;
        private Vector2 _baseSpacing;
        private VisualElement _area;

        private Rect _lastArea;
        private Vector2 _lastCanvasSize;

        public BoardLayout(CardButton[] cards, UIDocument document)
        {
            _cards = cards;
            _document = document;
        }

        public void Start()
        {
            if (_cards.Length == 0) return;

            _board = (RectTransform)_cards[0].transform.parent;
            _grid = _board.GetComponent<GridLayoutGroup>();
            _canvasRect = (RectTransform)_board.GetComponentInParent<Canvas>().rootCanvas.transform;
            _area = _document.rootVisualElement.Q<VisualElement>(BoardAreaName);

            _baseCell = _grid.cellSize;
            _baseSpacing = _grid.spacing;
            _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _grid.childAlignment = TextAnchor.MiddleCenter;
            _grid.padding = new RectOffset();
        }

        public void LateTick()
        {
            if (_grid == null || _area?.panel == null) return;

            Rect area = _area.worldBound;
            Vector2 panelSize = _area.panel.visualTree.layout.size;
            Vector2 canvasSize = _canvasRect.rect.size;
            if (area.width <= 0 || area.height <= 0 || panelSize.x <= 0 || panelSize.y <= 0) return;
            if (area == _lastArea && canvasSize == _lastCanvasSize) return;

            _lastArea = area;
            _lastCanvasSize = canvasSize;
            Apply(area, panelSize, canvasSize);
        }

        private void Apply(Rect area, Vector2 panelSize, Vector2 canvasSize)
        {
            // Panel units (y down) -> normalized -> canvas units (y up).
            Vector2 toCanvas = new Vector2(canvasSize.x / panelSize.x, canvasSize.y / panelSize.y);
            float width = Mathf.Max(0f, area.width - AreaPadding * 2f) * toCanvas.x;
            float height = Mathf.Max(0f, area.height - AreaPadding * 2f) * toCanvas.y;
            Vector2 center = new Vector2(area.center.x / panelSize.x, 1f - area.center.y / panelSize.y);

            int count = _cards.Length;

            // Only full rows (column counts that divide the card count). Among layouts whose cards are
            // nearly as big as the best one, prefer more columns: 4x6 reads better than 3x8.
            float bestScale = 0f;
            for (int columns = 1; columns <= count; columns++)
            {
                if (count % columns == 0)
                    bestScale = Mathf.Max(bestScale, FitScale(columns, count, width, height, out _));
            }

            int bestColumns = 1;
            Vector2 bestContent = Vector2.zero;
            for (int columns = 1; columns <= count; columns++)
            {
                if (count % columns != 0) continue;

                float scale = FitScale(columns, count, width, height, out var content);
                if (scale >= bestScale * 0.95f)
                {
                    bestColumns = columns;
                    bestContent = content;
                }
            }

            float finalScale = FitScale(bestColumns, count, width, height, out _);

            _grid.constraintCount = bestColumns;
            _board.anchorMin = center;
            _board.anchorMax = center;
            _board.pivot = new Vector2(0.5f, 0.5f);
            _board.anchoredPosition = Vector2.zero;
            _board.sizeDelta = bestContent;
            _board.localScale = new Vector3(finalScale, finalScale, 1f);
        }

        private float FitScale(int columns, int count, float width, float height, out Vector2 content)
        {
            int rows = Mathf.CeilToInt(count / (float)columns);
            content = new Vector2(
                columns * _baseCell.x + (columns - 1) * _baseSpacing.x,
                rows * _baseCell.y + (rows - 1) * _baseSpacing.y);

            return Mathf.Min(width / content.x, height / content.y, MaxScale);
        }
    }
}
