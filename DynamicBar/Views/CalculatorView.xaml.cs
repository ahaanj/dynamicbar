using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DynamicBar.Core;

namespace DynamicBar.Views;

public partial class CalculatorView : UserControl
{
    internal CalculatorView()
    {
        InitializeComponent();
        foreach (var key in new[] { "7", "8", "9", "÷", "(", "4", "5", "6", "×", ")", "1", "2", "3", "−", "Clear", "0", ".", "=", "+", "⌫" })
        {
            var button = new Button { Content = key, Margin = new Thickness(2), MinHeight = 34 };
            if (key == "=") button.Style = (Style)FindResource("Primary");
            button.Click += (_, _) => Press(key); Keys.Children.Add(button);
        }
    }
    internal void FocusInput() { Input.Focus(); Input.CaretIndex = Input.Text.Length; }
    private void Edited(object sender, TextChangedEventArgs e)
    {
        if (CopyButton == null) return;
        Result.Text = Input.Text.Length == 0 ? "0" : "…"; CopyButton.IsEnabled = false;
    }
    private void Press(string key)
    {
        if (key == "=") Evaluate();
        else if (key == "Clear") Input.Clear();
        else if (key == "⌫")
        {
            if (Input.SelectionLength == 0 && Input.CaretIndex > 0) Input.Select(Input.CaretIndex - 1, 1);
            Input.SelectedText = "";
        }
        else
        {
            var at = Input.SelectionStart;
            Input.SelectedText = key; Input.CaretIndex = at + key.Length;
        }
        Input.Focus();
    }
    private void InputKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Evaluate(); e.Handled = true; }
    }
    private void InputText(object sender, TextCompositionEventArgs e)
    {
        if (e.Text == "=") { Evaluate(); e.Handled = true; }
    }
    private void Evaluate()
    {
        try { Result.Text = Calculator.Evaluate(Input.Text); CopyButton.IsEnabled = true; }
        catch (FormatException ex) { Result.Text = ex.Message; CopyButton.IsEnabled = false; }
    }
    private void Copy(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(Result.Text); }
        catch (ExternalException) { CopyButton.ToolTip = "Clipboard busy. Try again."; }
    }
}
