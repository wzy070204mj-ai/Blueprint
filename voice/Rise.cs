using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

internal static class Rise
{
    static Duration Ms(int ms) { return new Duration(TimeSpan.FromMilliseconds(ms)); }

    static void Expand(ScaleTransform scale, DependencyProperty axis, double start, int duration)
    {
        var curve = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        curve.KeyFrames.Add(new DiscreteDoubleKeyFrame(start, TimeSpan.Zero));
        curve.KeyFrames.Add(new EasingDoubleKeyFrame(1.009, TimeSpan.FromMilliseconds(duration * .76),
            new CubicEase { EasingMode = EasingMode.EaseOut }));
        curve.KeyFrames.Add(new EasingDoubleKeyFrame(1, TimeSpan.FromMilliseconds(duration),
            new SineEase { EasingMode = EasingMode.EaseInOut }));
        scale.BeginAnimation(axis, curve);
    }

    public static void Open(FrameworkElement surface, bool large)
    {
        var scale = new ScaleTransform();
        var lift = new TranslateTransform();
        var group = new TransformGroup();
        group.Children.Add(scale);
        group.Children.Add(lift);
        surface.RenderTransformOrigin = new Point(.5, 1);
        surface.RenderTransform = group;
        surface.Opacity = 1;
        surface.IsHitTestVisible = true;
        int duration = large ? 385 : 290;
        Expand(scale, ScaleTransform.ScaleXProperty, large ? .48 : .61, duration);
        Expand(scale, ScaleTransform.ScaleYProperty, large ? .07 : .15, duration);
        lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(large ? 104 : 28, 0, Ms(duration - 45)) {
            EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
        });
        surface.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ms(large ? 155 : 125)) { FillBehavior = FillBehavior.Stop });
    }

    public static void Close(FrameworkElement surface, bool large, Action done)
    {
        var group = surface.RenderTransform as TransformGroup;
        if (group == null || group.Children.Count != 2) { done(); return; }
        surface.IsHitTestVisible = false;
        var scale = (ScaleTransform)group.Children[0];
        var lift = (TranslateTransform)group.Children[1];
        var duration = Ms(large ? 185 : 125);
        var easing = new QuadraticEase { EasingMode = EasingMode.EaseIn };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(.61, duration) { EasingFunction = easing });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(.16, duration) { EasingFunction = easing });
        lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(large ? 104 : 28, duration) { EasingFunction = easing });
        var fade = new DoubleAnimation(0, duration) { EasingFunction = easing };
        fade.Completed += (s,e) => done();
        surface.BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
