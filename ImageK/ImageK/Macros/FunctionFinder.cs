using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ImageK.Plugin.Frame;
using static ImageK.Macros.MacroConstants;

namespace ImageK.Macros
{
    /// <summary>Implements the text editor's Macros/Find Functions command.</summary>
    public class FunctionFinder
    {
        private readonly Editor? editor;
        private Form? dialog;
        private TextBox? prompt;
        private ListBox? functionsList;
        private readonly List<string> allFunctions;

        public FunctionFinder() : this(null)
        {
        }

        public FunctionFinder(Editor? editor)
        {
            this.editor = editor;
            allFunctions = getAllFunctionNames();
            if (IJ.GetInstance() != null || editor != null)
                showDialog();
        }

        public static List<string> getAllFunctionNames()
        {
            var names = new List<string>();
            names.AddRange(functions);
            names.AddRange(numericFunctions);
            names.AddRange(stringFunctions);
            names.AddRange(arrayFunctions);
            names.AddRange(variableFunctions);
            return names.Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static List<string> findFunctions(string? query)
        {
            var all = getAllFunctionNames();
            if (string.IsNullOrWhiteSpace(query))
                return all;
            string q = query.Trim();
            return all.Where(f => f.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        public void showDialog()
        {
            dialog = new Form
            {
                Text = "Built-in Functions",
                Width = 360,
                Height = 420,
                StartPosition = FormStartPosition.CenterScreen
            };
            prompt = new TextBox { Dock = DockStyle.Top };
            functionsList = new ListBox { Dock = DockStyle.Fill };
            var buttonPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 38 };
            var insertButton = new Button { Text = "Insert", AutoSize = true };
            var closeButton = new Button { Text = "Close", AutoSize = true };

            void refresh()
            {
                functionsList.Items.Clear();
                foreach (string name in findFunctions(prompt.Text))
                    functionsList.Items.Add(name);
            }

            prompt.TextChanged += (_, _) => refresh();
            insertButton.Click += (_, _) =>
            {
                if (functionsList.SelectedItem is string sel && editor != null)
                    editor.insertText(sel);
            };
            closeButton.Click += (_, _) => dialog.Close();

            buttonPanel.Controls.Add(insertButton);
            buttonPanel.Controls.Add(closeButton);
            dialog.Controls.Add(functionsList);
            dialog.Controls.Add(prompt);
            dialog.Controls.Add(buttonPanel);
            refresh();
            dialog.Show();
        }
    }
}
