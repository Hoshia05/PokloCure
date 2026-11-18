using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

public class FieldItemBase : MonoBehaviour
{
    [SerializeField]
    protected SpriteRenderer _itemSprite;
    [SerializeField]
    public AudioClip _obtainSound;

    private float _movementSpeed = 20f;

    private float floatHeight = 0.1f; // Maximum float height
    private float floatSpeed = 2f; // Speed of floating
    private Vector2 startPos;

    protected bool isPicked = false;
    private Transform _playerTransform;
    private bool _startPosInitialized;

    public bool IsPicked => isPicked;

    protected virtual void OnEnable()
    {
        if (!_startPosInitialized)
        {
            startPos = _itemSprite.transform.localPosition;
            _startPosInitialized = true;
        }
        else
        {
            _itemSprite.transform.localPosition = startPos;
        }
    }

    protected virtual void OnDisable()
    {
        isPicked = false;
    }

    protected virtual void Update()
    {
        if (isPicked)
        {
            TransformToPlayer();
        }
        else
        {
            FloatStep();
        }
    }

    public void PickedByPlayer(Transform PlayerTransform)
    {
        if (isPicked)
            return;

        isPicked = true;
        _playerTransform = PlayerTransform;
        _itemSprite.transform.localPosition = startPos;
    }

    public void TransformToPlayer()
    {
        if (isPicked)
        {
            // 플레이어가 파괴된 경우(사망) 따라가지 않는다
            if (_playerTransform != null)
                transform.position = Vector2.MoveTowards(transform.position, _playerTransform.position, _movementSpeed * Time.deltaTime);
        }
    }

    protected void FloatStep()
    {
        float newY = startPos.y + (Mathf.Sin(Time.time * floatSpeed) + 1f) * floatHeight;
        Vector3 localPos = _itemSprite.transform.localPosition;
        _itemSprite.transform.localPosition = new Vector2(localPos.x, newY);
    }
}
