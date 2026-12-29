using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class GameWonExitButton : MonoBehaviour
{
    public UnityEvent onExit;

    public void click()
    {
        onExit.Invoke();
    }
}
