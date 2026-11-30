using System.Collections.Generic;
using UnityEngine;

public class FireBar : MonoBehaviour
{
    [Header("火の玉の設定")]
    [SerializeField] private GameObject fireBallPrefab;
    [SerializeField] private int ballCount = 5;          // 並べる火の玉の数
    [SerializeField] private float spacing = 0.6f;       // 火の玉同士の間隔
    [SerializeField] private float startOffset = 0.6f;   // 中心からの開始距離

    [Header("回転設定")]
    [SerializeField] private float rotationSpeed = 90f;  // 回転速度（度/秒、マイナスで逆回転）

    [Header("ダメージ設定")]
    [SerializeField] private int damage = 999;

    private readonly List<GameObject> spawnedBalls = new List<GameObject>();

    private void Start()
    {
        SpawnFireBalls();
    }

    private void Update()
    {
        // 中心軸を回転させる（子オブジェクトの火の玉も一緒に回る）
        transform.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);
    }

    private void SpawnFireBalls()
    {
        if (fireBallPrefab == null) return;

        for (int i = 0; i < ballCount; i++)
        {
            float dist = startOffset + spacing * i;
            Vector3 localPos = new Vector3(dist, 0f, 0f);

            GameObject ball = Instantiate(fireBallPrefab, transform);
            ball.transform.localPosition = localPos;
            ball.transform.localRotation = Quaternion.identity;

            FireBarBall ballScript = ball.GetComponent<FireBarBall>();
            if (ballScript == null)
            {
                ballScript = ball.AddComponent<FireBarBall>();
            }
            ballScript.Initialize(damage);

            spawnedBalls.Add(ball);
        }
    }
}