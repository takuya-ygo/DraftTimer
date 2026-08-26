using System;
using System.Collections.Generic;
using System.Text;

namespace DraftTimer
{
    public enum PassDirectionMode
    {
        Alternate, // パックごとに交互（奇数=初期値、偶数=反転）
        Fixed      // 常に固定（InitialDirection を使う）
    }
}
