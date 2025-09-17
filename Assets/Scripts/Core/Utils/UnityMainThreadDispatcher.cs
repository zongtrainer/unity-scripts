using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SmartTeaching.Communication
{
    /// <summary>
    /// 메인 스레드에서 액션을 실행하기 위한 디스패처
    /// ROS2 콜백을 Unity 메인 스레드로 전달
    /// </summary>
    public class UnityMainThreadDispatcher : MonoBehaviour
    {
        private static UnityMainThreadDispatcher instance;
        private readonly Queue<Action> actionQueue = new Queue<Action>();
        private readonly object lockObject = new object();

        public static UnityMainThreadDispatcher Instance()
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<UnityMainThreadDispatcher>();
                
                if (instance == null)
                {
                    GameObject go = new GameObject("UnityMainThreadDispatcher");
                    instance = go.AddComponent<UnityMainThreadDispatcher>();
                    DontDestroyOnLoad(go);
                }
            }
            
            return instance;
        }

        private void Awake()
        {
            if (instance == null)
            {
                instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void Update()
        {
            lock (lockObject)
            {
                while (actionQueue.Count > 0)
                {
                    var action = actionQueue.Dequeue();
                    try
                    {
                        action.Invoke();
                    }
                    catch (Exception e)
                    {
                        Debug.LogError($"[UnityMainThreadDispatcher] Error executing action: {e}");
                    }
                }
            }
        }

        public void Enqueue(Action action)
        {
            if (action == null) return;

            lock (lockObject)
            {
                actionQueue.Enqueue(action);
            }
        }

        public void Enqueue(IEnumerator coroutine)
        {
            if (coroutine == null) return;

            Enqueue(() => StartCoroutine(coroutine));
        }
    }
}