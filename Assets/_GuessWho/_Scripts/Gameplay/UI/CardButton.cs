using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GuessWho
{
    [RequireComponent(typeof(Image), typeof(CanvasGroup))]
    public class CardButton : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public event Action<bool> OnCardFlipped;

        private const float ANIMATION_DURATION = 0.2f;
        // A flipped card stays in its slot as a dark tile, so the remaining candidates stand out.
        private const float FLIPPED_BRIGHTNESS = 0.5f;

        [SerializeField] private Image _character;
        [SerializeField] private Image _mark;

        private bool _isFlipped;
        private bool _isAnimating;

        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;
        private Image _bg;
        private TextMeshProUGUI _label;
        private Color _bgColor;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            _canvasGroup = GetComponent<CanvasGroup>();
            _bg = GetComponent<Image>();
            _label = GetComponentInChildren<TextMeshProUGUI>();
            _bgColor = _bg.color;
        }

        public void Initialize(Sprite sprite, string name)
        {
            _character.sprite = sprite;
            _label.text = name;
        }

        /// <summary>Instantly returns the card to its face-up state (used for a rematch).</summary>
        public void ResetCard()
        {
            _rectTransform.DOKill();
            _rectTransform.localRotation = Quaternion.identity;
            _rectTransform.localScale = Vector3.one;
            _canvasGroup.alpha = 1f;
            _isAnimating = false;

            SetFlipped(false);
        }

        private void FlipCard()
        {
            if (_isAnimating)
                return;

            _isAnimating = true;
            _rectTransform.DOKill();

            Sequence sequence = DOTween.Sequence();
            sequence.Append
            (
                _rectTransform
                    .DOLocalRotate(new Vector3(0f, 90f, 0f), ANIMATION_DURATION * 0.5f)
                    .SetEase(Ease.InOutSine)
            );
            sequence.AppendCallback(() => SetFlipped(!_isFlipped));
            sequence.Append
            (
                _rectTransform
                    .DOLocalRotate(Vector3.zero, ANIMATION_DURATION * 0.5f)
                    .SetEase(Ease.InOutSine)
            );
            sequence.OnComplete(() =>
            {
                OnCardFlipped?.Invoke(_isFlipped);
                _isAnimating = false;
            });
        }

        private void SetFlipped(bool flipped)
        {
            _isFlipped = flipped;
            _mark.gameObject.SetActive(flipped);
            _label.gameObject.SetActive(!flipped);
            _character.gameObject.SetActive(!flipped);

            var dark = _bgColor * FLIPPED_BRIGHTNESS;
            dark.a = _bgColor.a;
            _bg.color = flipped ? dark : _bgColor;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _rectTransform.DOScale(1.1f, ANIMATION_DURATION).From(1f).SetEase(Ease.OutBack);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _rectTransform.DOScale(1f, ANIMATION_DURATION).From(1.1f).SetEase(Ease.OutBack);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _canvasGroup.DOFade(0.5f, ANIMATION_DURATION).From(1f).SetEase(Ease.OutBack);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerCurrentRaycast.gameObject == gameObject ||
                eventData.pointerCurrentRaycast.gameObject == _mark.gameObject)
            {
                FlipCard();
            }

            _canvasGroup.DOFade(1f, ANIMATION_DURATION).From(0.5f).SetEase(Ease.OutBack);
        }
    }
}
