using UnityEngine;
using TMPro;

public class TimerUI : MonoBehaviour
{
    public EnemySpawner spawner;
    public TMP_Text text;
    private float nextJump;

    private void Update()
    {
        if (spawner == null || text == null) return;

        // JIM's fight: the clock no longer tells the time (FourthWall).
        if (FourthWall.HandFight)
        {
            if (Time.unscaledTime < nextJump) return;
            nextJump = Time.unscaledTime + Random.Range(0.05f, 0.35f);
            text.text = string.Format("{0:00}:{1:00}", Random.Range(0, 100), Random.Range(0, 100));
            return;
        }

        // (a level to survive: the clock stops when the time is up)
        float time = LevelManager.Instance != null ? LevelManager.Instance.ClockTime(spawner.RunTime) : spawner.RunTime;
        int minutes = Mathf.FloorToInt(time / 60f);
        int seconds = Mathf.FloorToInt(time % 60f);
        text.text = string.Format("{0:00}:{1:00}", minutes, seconds);
    }
}
