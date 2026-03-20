using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;
using System.Threading;
using Cysharp.Threading.Tasks;

public enum UIAnimType
{
    // --- 一、基础入场 / 出场动效 ---
    FadeIn,
    FadeOut,
    SlideInLeft,
    SlideInRight,
    SlideInTop,
    SlideInBottom,
    ZoomIn,
    ZoomOut,
    RotateIn,
    FlipHorizontal,
    Collapse,
    Expand,

    // --- 二、交互反馈动效 ---
    HoverLighten,
    HoverLift,
    PressShrink,
    Ripple,
    CursorFollow,

    // --- 三、滚动触发动效 (模拟展示) ---
    ScrollFadeIn, // 假设在Scroll时调用
    NumberCountUp,

    // --- 四、加载与状态动效 ---
    Spinner,
    SkeletonPulse,
    ProgressBar,
    PulseFlash,
    GradientFlow, // 使用位置移动模拟

    // --- 五、内容切换动效 ---
    ModalPop,
    DrawerSlideInRight,

    // --- 六、高级常用动效 ---
    BounceIn,
    ShakeError,
    BreathLoop,
    MotionPath,
    Card3DFlip,

    // --- 七、文字动效 ---
    Typewriter,
    TextPopIn,
    TextColorGradient
}

public static class UIToolkitAnimator
{
    // 用于存储元素当前正在运行的动画的 Cancellation Token Source
    private static Dictionary<VisualElement, CancellationTokenSource> _activeTasks = new Dictionary<VisualElement, CancellationTokenSource>();

    public static void StopCustomAnimation(this VisualElement element)
    {
        if (_activeTasks.TryGetValue(element, out CancellationTokenSource cts))
        {
            cts.Cancel();
            cts.Dispose();
            _activeTasks.Remove(element);
        }
    }

    private static CancellationToken GetCancellationToken(this VisualElement element)
    {
        element.StopCustomAnimation();
        var cts = new CancellationTokenSource();
        _activeTasks[element] = cts;
        return cts.Token;
    }

    /// <summary>
    /// 为指定的 VisualElement 播放预设的动画效果
    /// </summary>
    public static ValueAnimation<float> PlayAnimation(this VisualElement element, UIAnimType animType, int durationMs = 500, Action onComplete = null)
    {
        if (element == null) return null;

        ValueAnimation<float> anim = null;
        element.StopCustomAnimation(); // 停止可能存在的自定义任务

        switch (animType)
        {
            // ================= 一、基础入场 / 出场动效 =================
            case UIAnimType.FadeIn:
                element.style.opacity = 0f;
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => e.style.opacity = v);
                break;
            case UIAnimType.FadeOut:
                element.style.opacity = 1f;
                anim = element.experimental.animation.Start(1f, 0f, durationMs, (e, v) => e.style.opacity = v);
                break;
            case UIAnimType.SlideInLeft:
                element.style.translate = new Translate(new Length(-100, LengthUnit.Percent), 0);
                anim = element.experimental.animation.Start(-100f, 0f, durationMs, (e, v) => e.style.translate = new Translate(new Length(v, LengthUnit.Percent), 0)).Ease(Easing.OutCubic);
                break;
            case UIAnimType.SlideInRight:
                element.style.translate = new Translate(new Length(100, LengthUnit.Percent), 0);
                anim = element.experimental.animation.Start(100f, 0f, durationMs, (e, v) => e.style.translate = new Translate(new Length(v, LengthUnit.Percent), 0)).Ease(Easing.OutCubic);
                break;
            case UIAnimType.SlideInTop:
                element.style.translate = new Translate(0, new Length(-100, LengthUnit.Percent));
                anim = element.experimental.animation.Start(-100f, 0f, durationMs, (e, v) => e.style.translate = new Translate(0, new Length(v, LengthUnit.Percent))).Ease(Easing.OutCubic);
                break;
            case UIAnimType.SlideInBottom:
                element.style.translate = new Translate(0, new Length(100, LengthUnit.Percent));
                anim = element.experimental.animation.Start(100f, 0f, durationMs, (e, v) => e.style.translate = new Translate(0, new Length(v, LengthUnit.Percent))).Ease(Easing.OutCubic);
                break;
            case UIAnimType.ZoomIn:
                element.style.scale = new Scale(new Vector2(0, 0));
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => e.style.scale = new Scale(new Vector2(v, v))).Ease(Easing.OutBack);
                break;
            case UIAnimType.ZoomOut:
                element.style.scale = new Scale(new Vector2(1, 1));
                anim = element.experimental.animation.Start(1f, 0f, durationMs, (e, v) => e.style.scale = new Scale(new Vector2(v, v))).Ease(Easing.InBack);
                break;
            case UIAnimType.RotateIn:
                element.style.rotate = new Rotate(new Angle(-90, AngleUnit.Degree));
                element.style.opacity = 0f;
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => {
                    e.style.rotate = new Rotate(new Angle(-90f * (1 - v), AngleUnit.Degree));
                    e.style.opacity = v;
                }).Ease(Easing.OutCubic);
                break;
            case UIAnimType.FlipHorizontal:
                element.style.scale = new Scale(new Vector2(0, 1));
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => e.style.scale = new Scale(new Vector2(v, 1))).Ease(Easing.OutCubic);
                break;
            case UIAnimType.Collapse:
                // 假设原本 height 是100%或者固定值，这里简单演示比例缩放高度
                anim = element.experimental.animation.Start(1f, 0f, durationMs, (e, v) => {
                    e.style.scale = new Scale(new Vector2(1, v));
                    e.style.transformOrigin = new TransformOrigin(new Length(50, LengthUnit.Percent), new Length(0, LengthUnit.Percent));
                }).Ease(Easing.OutCubic);
                break;
            case UIAnimType.Expand:
                element.style.scale = new Scale(new Vector2(1, 0));
                element.style.transformOrigin = new TransformOrigin(new Length(50, LengthUnit.Percent), new Length(0, LengthUnit.Percent));
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => e.style.scale = new Scale(new Vector2(1, v))).Ease(Easing.OutCubic);
                break;

            // ================= 二、交互反馈动效 =================
            case UIAnimType.HoverLighten:
                // 简单的放大一点并变透明一点模拟发亮
                anim = element.experimental.animation.Start(0f, 1f, 200, (e, v) => {
                    e.style.scale = new Scale(new Vector2(1f + 0.05f * v, 1f + 0.05f * v));
                });
                break;
            case UIAnimType.HoverLift:
                anim = element.experimental.animation.Start(0f, 1f, 200, (e, v) => {
                    e.style.translate = new Translate(0, new Length(-10 * v, LengthUnit.Pixel));
                    // UIToolkit暂时不支持动态修改box-shadow的Spread/Blur，只能位移模拟
                });
                break;
            case UIAnimType.PressShrink:
                anim = element.experimental.animation.Start(0f, 1f, 100, (e, v) => {
                    e.style.scale = new Scale(new Vector2(1f - 0.05f * v, 1f - 0.05f * v));
                });
                break;
            case UIAnimType.Ripple:
                PlayRipple(element);
                return null;
            case UIAnimType.CursorFollow:
                // 这里只演示归位，真实跟随需要绑定 mouseMove 事件
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => {
                    float offset = Mathf.Sin(v * Mathf.PI * 4) * 10f * (1-v);
                    e.style.translate = new Translate(new Length(offset, LengthUnit.Pixel), new Length(offset * 0.5f, LengthUnit.Pixel));
                });
                break;

            // ================= 三、滚动触发动效 =================
            case UIAnimType.ScrollFadeIn:
                element.style.opacity = 0f;
                element.style.translate = new Translate(0, new Length(50, LengthUnit.Pixel));
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => {
                    e.style.opacity = v;
                    e.style.translate = new Translate(0, new Length(50 * (1-v), LengthUnit.Pixel));
                }).Ease(Easing.OutCubic);
                break;
            case UIAnimType.NumberCountUp:
                if (element is Label lbl) {
                    anim = element.experimental.animation.Start(0f, 100f, durationMs, (e, v) => {
                        ((Label)e).text = Mathf.RoundToInt(v).ToString();
                    });
                }
                break;

            // ================= 四、加载与状态动效 =================
            case UIAnimType.Spinner:
                LoopRotate(element, element.GetCancellationToken()).Forget();
                return null;
            case UIAnimType.SkeletonPulse:
                element.style.backgroundColor = new Color(0.8f, 0.8f, 0.8f);
                LoopPulseAlpha(element, element.GetCancellationToken()).Forget();
                return null;
            case UIAnimType.ProgressBar:
                element.style.scale = new Scale(new Vector2(0, 1));
                element.style.transformOrigin = new TransformOrigin(0, 50);
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => e.style.scale = new Scale(new Vector2(v, 1))).Ease(Easing.InOutCubic);
                break;
            case UIAnimType.PulseFlash:
                LoopPulseScale(element, element.GetCancellationToken()).Forget();
                return null;
            case UIAnimType.GradientFlow:
                // 使用内部一个宽大的元素平移来模拟渐变流
                PlayGradientFlow(element);
                return null;

            // ================= 五、内容切换动效 =================
            case UIAnimType.ModalPop:
                element.style.scale = new Scale(new Vector2(0.8f, 0.8f));
                element.style.opacity = 0f;
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => {
                    e.style.scale = new Scale(new Vector2(0.8f + 0.2f * v, 0.8f + 0.2f * v));
                    e.style.opacity = v;
                }).Ease(Easing.OutBack);
                break;
            case UIAnimType.DrawerSlideInRight:
                element.style.translate = new Translate(new Length(100, LengthUnit.Percent), 0);
                anim = element.experimental.animation.Start(100f, 0f, durationMs, (e, v) => e.style.translate = new Translate(new Length(v, LengthUnit.Percent), 0)).Ease(Easing.OutCubic);
                break;

            // ================= 六、高级常用动效 =================
            case UIAnimType.BounceIn:
                element.style.scale = new Scale(new Vector2(0, 0));
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => e.style.scale = new Scale(new Vector2(v, v))).Ease(Easing.OutBounce);
                break;
            case UIAnimType.ShakeError:
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => {
                    float shakeAmt = Mathf.Sin(v * Mathf.PI * 6) * (1 - v) * 15f; // 阻尼震动
                    e.style.translate = new Translate(new Length(shakeAmt, LengthUnit.Pixel), 0);
                });
                break;
            case UIAnimType.BreathLoop:
                LoopBreath(element, element.GetCancellationToken()).Forget();
                return null;
            case UIAnimType.MotionPath:
                // 简单演示贝塞尔曲线路径运动 (抛物线)
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => {
                    float x = v * 200f - 100f; // -100 to 100
                    float y = -Mathf.Sin(v * Mathf.PI) * 100f; // 向上抛
                    e.style.translate = new Translate(new Length(x, LengthUnit.Pixel), new Length(y, LengthUnit.Pixel));
                }).Ease(Easing.InOutSine);
                break;
            case UIAnimType.Card3DFlip:
                // UI Toolkit 没有真3D，用缩放+颜色变化模拟3D翻转
                anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => {
                    float scaleX = Mathf.Cos(v * Mathf.PI); // 1 -> 0 -> -1
                    e.style.scale = new Scale(new Vector2(Mathf.Abs(scaleX), 1));
                    // 模拟背光变暗
                    float colorMult = Mathf.Abs(scaleX) * 0.5f + 0.5f;
                    e.style.unityBackgroundImageTintColor = new Color(colorMult, colorMult, colorMult);
                });
                break;

            // ================= 七、文字动效 =================
            case UIAnimType.Typewriter:
                if (element is Label twLabel)
                {
                    string fullText = "This is a Typewriter Effect...";
                    twLabel.text = "";
                    TypewriterRoutine(twLabel, fullText, durationMs, element.GetCancellationToken()).Forget();
                }
                return null;
            case UIAnimType.TextPopIn:
                if (element is Label popLabel)
                {
                    string fullText = "Pop In Text!";
                    TextPopRoutine(popLabel, fullText, durationMs, element.GetCancellationToken()).Forget();
                }
                return null;
            case UIAnimType.TextColorGradient:
                if (element is Label colLabel)
                {
                    anim = element.experimental.animation.Start(0f, 1f, durationMs, (e, v) => {
                        Color c = Color.HSVToRGB(v % 1f, 0.8f, 0.9f);
                        ((Label)e).style.color = c;
                    });
                }
                break;
        }

        if (anim != null && onComplete != null)
        {
            anim.OnCompleted(onComplete);
        }

        return anim;
    }

    // ----------------- 辅助方法与 UniTask -----------------

    private static void PlayRipple(VisualElement target)
    {
        var ripple = new VisualElement();
        ripple.style.position = Position.Absolute;
        ripple.style.width = 10; ripple.style.height = 10;
        ripple.style.backgroundColor = new Color(1, 1, 1, 0.5f);
        ripple.style.borderTopLeftRadius = 50; ripple.style.borderTopRightRadius = 50;
        ripple.style.borderBottomLeftRadius = 50; ripple.style.borderBottomRightRadius = 50;
        // 居中
        ripple.style.left = new Length(50, LengthUnit.Percent);
        ripple.style.top = new Length(50, LengthUnit.Percent);
        ripple.style.translate = new Translate(new Length(-5, LengthUnit.Pixel), new Length(-5, LengthUnit.Pixel));
        
        target.Add(ripple);
        
        ripple.experimental.animation.Start(0f, 1f, 400, (e, v) => {
            e.style.scale = new Scale(new Vector2(1 + v * 20, 1 + v * 20));
            e.style.opacity = 1 - v;
        }).OnCompleted(() => {
            if (target.Contains(ripple)) target.Remove(ripple);
        });
    }

    private static void PlayGradientFlow(VisualElement target)
    {
        target.style.overflow = Overflow.Hidden;
        var flow = new VisualElement();
        flow.style.position = Position.Absolute;
        flow.style.width = new Length(200, LengthUnit.Percent);
        flow.style.height = new Length(100, LengthUnit.Percent);
        flow.style.backgroundColor = new Color(1, 1, 1, 0.3f);
        flow.style.rotate = new Rotate(new Angle(45, AngleUnit.Degree));
        target.Add(flow);

        LoopGradientFlow(flow, target.GetCancellationToken()).Forget();
    }

    private static async UniTaskVoid LoopGradientFlow(VisualElement flow, CancellationToken token)
    {
        float t = 0;
        while (!token.IsCancellationRequested)
        {
            t += 0.02f;
            float x = Mathf.Repeat(t, 2f) * 200f - 200f; // -200% 到 200%
            flow.style.translate = new Translate(new Length(x, LengthUnit.Percent), 0);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
    }

    private static async UniTaskVoid LoopRotate(VisualElement element, CancellationToken token)
    {
        float angle = 0;
        while (!token.IsCancellationRequested)
        {
            angle += 5f;
            element.style.rotate = new Rotate(new Angle(angle, AngleUnit.Degree));
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
    }

    private static async UniTaskVoid LoopPulseAlpha(VisualElement element, CancellationToken token)
    {
        float t = 0;
        while (!token.IsCancellationRequested)
        {
            t += 0.05f;
            element.style.opacity = 0.5f + Mathf.Sin(t) * 0.5f;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
    }

    private static async UniTaskVoid LoopPulseScale(VisualElement element, CancellationToken token)
    {
        float t = 0;
        while (!token.IsCancellationRequested)
        {
            t += 0.05f;
            float s = 1f + Mathf.Sin(t) * 0.1f;
            element.style.scale = new Scale(new Vector2(s, s));
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
    }

    private static async UniTaskVoid LoopBreath(VisualElement element, CancellationToken token)
    {
        float t = 0;
        while (!token.IsCancellationRequested)
        {
            t += 0.03f;
            float s = 1f + Mathf.Sin(t) * 0.05f;
            element.style.scale = new Scale(new Vector2(s, s));
            element.style.opacity = 0.8f + Mathf.Sin(t) * 0.2f;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
    }

    private static async UniTaskVoid TypewriterRoutine(Label label, string text, int durationMs, CancellationToken token)
    {
        int delayPerChar = durationMs / Mathf.Max(1, text.Length);
        for (int i = 0; i <= text.Length; i++)
        {
            if (token.IsCancellationRequested) break;
            label.text = text.Substring(0, i);
            await UniTask.Delay(delayPerChar, cancellationToken: token);
        }
    }

    private static async UniTaskVoid TextPopRoutine(Label label, string text, int durationMs, CancellationToken token)
    {
        label.text = "";
        int delayPerChar = durationMs / Mathf.Max(1, text.Length);
        string currentText = "";
        for (int i = 0; i < text.Length; i++)
        {
            if (token.IsCancellationRequested) break;
            currentText += text[i];
            label.text = currentText;
            // 简单的放大效果
            label.style.scale = new Scale(new Vector2(1.2f, 1.2f));
            await UniTask.Delay(delayPerChar / 2, cancellationToken: token);
            if (token.IsCancellationRequested) break;
            label.style.scale = new Scale(new Vector2(1f, 1f));
            await UniTask.Delay(delayPerChar / 2, cancellationToken: token);
        }
    }
}
