using UnityEngine;

// ---- Ticker: đồng hồ của lượt chơi + xử lý "chơi lại" ----
public class Ticker : MonoBehaviour
{
    void Update()
    {
        if (Run.WantRestart)
        {
            bool toMenu = Run.WantMenu;
            Run.WantRestart = false;
            Run.WantMenu = false;
            Boot.SkipMenu = !toMenu;
            Boot.Restart();
            return;
        }
        if (Run.Active) Run.Clock += Time.deltaTime;
    }
}
