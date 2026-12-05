using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using DrawCheck.Core;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace DrawCheck.App;

internal sealed class MainForm : Form
{
	private static readonly Color Green = Color.FromArgb(26, 127, 55);

	private static readonly Color Red = Color.FromArgb(198, 40, 40);

	private static readonly Color Orange = Color.FromArgb(217, 119, 6);

	private readonly Button _checkButton;

	private readonly Button _folderButton;

	private readonly CheckBox _subfolders;

	private readonly Button _exportButton;

	private readonly Panel _progressPanel;

	private readonly ProgressBar _progressBar;

	private readonly Label _progressLabel;

	private readonly Button _cancelButton;

	private readonly Label _summaryLabel;

	private readonly Label _infoLabel;

	private readonly SplitContainer _split;

	private readonly ListView _table;

	private readonly TreeView _tree;

	private readonly ToolStripStatusLabel _status;

	private DrawCheckConfig _config;

	private string _version;

	private DateTime _checkedAt;

	private ISldWorks _app;

	private DrawingContext _drawing;

	private CheckReport _report;

	private FolderRun _folderRun;

	private string _lastFolder;

	private Thread _worker;

	private volatile bool _cancelRequested;

	public MainForm()
	{
		Text = "DrawCheck " + Application.ProductVersion;
		base.ClientSize = new Size(1000, 680);
		MinimumSize = new Size(700, 450);
		base.StartPosition = FormStartPosition.CenterScreen;
		_checkButton = NewButton("Check active drawing", delegate
		{
			RunCheck();
		});
		_folderButton = NewButton("Check folder...", delegate
		{
			RunFolder();
		});
		_subfolders = new CheckBox
		{
			Text = "Include subfolders",
			Checked = true,
			AutoSize = true,
			Margin = new Padding(4, 8, 12, 0)
		};
		_exportButton = NewButton("Export report", delegate
		{
			ExportReport();
		});
		_exportButton.Enabled = false;
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Top,
			AutoSize = true,
			Padding = new Padding(6)
		};
		flowLayoutPanel.Controls.AddRange(new Control[4] { _checkButton, _folderButton, _subfolders, _exportButton });
		_progressBar = new ProgressBar
		{
			Dock = DockStyle.Fill,
			Minimum = 0
		};
		_progressLabel = new Label
		{
			Dock = DockStyle.Right,
			Width = 420,
			TextAlign = ContentAlignment.MiddleLeft,
			Padding = new Padding(8, 0, 0, 0),
			AutoEllipsis = true
		};
		_cancelButton = new Button
		{
			Text = "Cancel",
			Dock = DockStyle.Right,
			Width = 80
		};
		_cancelButton.Click += delegate
		{
			CancelFolder();
		};
		_progressPanel = new Panel
		{
			Dock = DockStyle.Top,
			Height = 28,
			Padding = new Padding(10, 3, 10, 3),
			Visible = false
		};
		_progressPanel.Controls.Add(_progressBar);
		_progressPanel.Controls.Add(_progressLabel);
		_progressPanel.Controls.Add(_cancelButton);
		_summaryLabel = new Label
		{
			Dock = DockStyle.Top,
			AutoSize = false,
			Height = 30,
			Padding = new Padding(10, 4, 10, 0),
			Font = new Font(Font.FontFamily, 12f, FontStyle.Bold),
			Text = "No check run yet."
		};
		_infoLabel = new Label
		{
			Dock = DockStyle.Top,
			AutoSize = false,
			Height = 22,
			Padding = new Padding(10, 0, 10, 0),
			AutoEllipsis = true
		};
		ImageList imageList = new ImageList
		{
			ImageSize = new Size(16, 16),
			ColorDepth = ColorDepth.Depth32Bit
		};
		imageList.Images.Add(CheckStatus.Ok.ToString(), Dot(Green));
		imageList.Images.Add(CheckStatus.Error.ToString(), Dot(Red));
		imageList.Images.Add(CheckStatus.Unverifiable.ToString(), Dot(Orange));
		_table = new ListView
		{
			Dock = DockStyle.Fill,
			View = System.Windows.Forms.View.Details,
			FullRowSelect = true,
			MultiSelect = false,
			HideSelection = false,
			SmallImageList = imageList
		};
		_table.Columns.Add("Drawing", 430);
		_table.Columns.Add("Status", 110);
		_table.Columns.Add("Errors", 70, HorizontalAlignment.Right);
		_table.Columns.Add("Unverifiable", 90, HorizontalAlignment.Right);
		_table.Columns.Add("Rules in error", 160);
		_table.SelectedIndexChanged += delegate
		{
			ShowSelectedDrawing();
		};
		_table.ItemActivate += delegate
		{
			OpenSelectedDrawing();
		};
		_tree = new TreeView
		{
			Dock = DockStyle.Fill,
			ImageList = imageList,
			ShowNodeToolTips = true,
			HideSelection = false,
			Font = new Font(Font.FontFamily, 9.5f)
		};
		_tree.NodeMouseDoubleClick += delegate(object s, TreeNodeMouseClickEventArgs e)
		{
			ShowInSolidWorks(e.Node);
		};
		_split = new SplitContainer
		{
			Dock = DockStyle.Fill,
			Orientation = Orientation.Horizontal,
			SplitterDistance = 220,
			Panel1Collapsed = true
		};
		_split.Panel1.Controls.Add(_table);
		_split.Panel2.Controls.Add(_tree);
		StatusStrip statusStrip = new StatusStrip();
		_status = new ToolStripStatusLabel
		{
			Spring = true,
			TextAlign = ContentAlignment.MiddleLeft
		};
		statusStrip.Items.Add(_status);
		base.Controls.Add(_split);
		base.Controls.Add(_infoLabel);
		base.Controls.Add(_summaryLabel);
		base.Controls.Add(_progressPanel);
		base.Controls.Add(flowLayoutPanel);
		base.Controls.Add(statusStrip);
		base.Load += delegate
		{
			LoadConfig();
		};
		base.FormClosing += OnClosing;
	}

	private static Button NewButton(string text, EventHandler click)
	{
		Button button = new Button();
		button.Text = text;
		button.AutoSize = true;
		button.Padding = new Padding(6, 2, 6, 2);
		button.Click += click;
		return button;
	}

	private void LoadConfig()
	{
		string text = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "drawcheck.config.json");
		try
		{
			_config = ConfigLoader.Load(text);
			_status.Text = "Configuration read: " + text;
		}
		catch (ConfigException ex)
		{
			_config = null;
			_checkButton.Enabled = false;
			_folderButton.Enabled = false;
			_summaryLabel.Text = "Configuration error: fix drawcheck.config.json and restart DrawCheck.";
			_summaryLabel.ForeColor = Red;
			_status.Text = text;
			MessageBox.Show(this, ex.Message, "DrawCheck - invalid configuration", MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}
	}

	private void RunCheck()
	{
		ClearResults(folderMode: false);
		_summaryLabel.Text = "Checking...";
		Cursor = Cursors.WaitCursor;
		Application.DoEvents();
		try
		{
			_app = SwConnection.TryGetRunning(out var error);
			if (_app == null)
			{
				Fail(error);
				return;
			}
			IModelDoc2 doc = _app.ActiveDoc as IModelDoc2;
			_drawing = DrawingContext.TryCreate(_app, doc, out error);
			if (_drawing == null)
			{
				Fail(error + " Open a drawing (.SLDDRW) and make it the active window.");
				return;
			}
			_version = SwVersion.Describe(_app.RevisionNumber());
			_checkedAt = DateTime.Now;
			_report = CheckEngine.Run(_drawing, _config);
			SetSummary(_report.SummaryText, _report.ErrorCount, _report.UnverifiableCount);
			string text = _report.DrawingTitle + "   |   " + _version + "   |   " + _checkedAt.ToString("yyyy-MM-dd HH:mm");
			if (_report.DisabledRuleIds.Count > 0)
			{
				text = text + "   |   Disabled in configuration: " + string.Join(", ", _report.DisabledRuleIds);
			}
			_infoLabel.Text = text;
			FillTree(_report);
			_exportButton.Enabled = true;
			_status.Text = "Double-click a line to show it in SOLIDWORKS.";
		}
		catch (Exception ex) when (ex is COMException || ex is InvalidComObjectException)
		{
			Fail("SOLIDWORKS did not answer (" + ex.Message + "). Try again.");
		}
		finally
		{
			Cursor = Cursors.Default;
		}
	}

	private void Fail(string message)
	{
		_drawing = null;
		_summaryLabel.Text = "Not checked.";
		MessageBox.Show(this, message, "DrawCheck", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
	}

	private void RunFolder()
	{
		string folder;
		using (FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog
		{
			Description = "Choose the folder whose drawings (.slddrw) DrawCheck will check.",
			ShowNewFolderButton = false,
			SelectedPath = (_lastFolder ?? string.Empty)
		})
		{
			if (folderBrowserDialog.ShowDialog(this) != DialogResult.OK)
			{
				return;
			}
			folder = folderBrowserDialog.SelectedPath;
		}
		_lastFolder = folder;
		bool include = _subfolders.Checked;
		int count;
		try
		{
			count = FolderCheck.FindDrawings(folder, include).Count;
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			MessageBox.Show(this, "The folder cannot be read: " + ex.Message, "DrawCheck", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
			return;
		}
		if (count == 0)
		{
			MessageBox.Show(this, "No drawing (.slddrw) in " + folder + (include ? " or its subfolders." : ".") + (include ? "" : " Tick \"Include subfolders\" to look deeper."), "DrawCheck", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
			return;
		}
		ClearResults(folderMode: true);
		SetRunning(running: true, count);
		_summaryLabel.Text = "Checking " + count + ((count == 1) ? " drawing..." : " drawings...");
		_infoLabel.Text = folder;
		_cancelRequested = false;
		DrawCheckConfig config = _config;
		_worker = new Thread((ThreadStart)delegate
		{
			FolderRun run = null;
			string version = null;
			string failure = null;
			try
			{
				string error;
				ISldWorks sldWorks = SwConnection.TryGetRunning(out error);
				if (sldWorks == null)
				{
					failure = error;
				}
				else
				{
					version = SwVersion.Describe(sldWorks.RevisionNumber());
					run = FolderCheck.Run(sldWorks, folder, include, config, delegate(int i, int n, string name)
					{
						BeginInvoke((Action)delegate
						{
							ShowProgress(i, n, name);
						});
					}, () => _cancelRequested);
				}
			}
			catch (Exception ex2)
			{
				failure = "The folder check stopped: " + ex2.Message;
			}
			BeginInvoke((Action)delegate
			{
				FolderDone(run, version, failure);
			});
		});
		_worker.IsBackground = true;
		_worker.SetApartmentState(ApartmentState.MTA);
		_worker.Start();
	}

	private void ShowProgress(int index, int total, string name)
	{
		_progressBar.Maximum = total;
		_progressBar.Value = index - 1;
		_progressLabel.Text = index + " / " + total + " - " + name;
	}

	private void CancelFolder()
	{
		_cancelRequested = true;
		_cancelButton.Enabled = false;
		_progressLabel.Text = "Cancelling after the current drawing...";
	}

	private void FolderDone(FolderRun run, string version, string failure)
	{
		_worker = null;
		SetRunning(running: false, 0);
		if (run == null)
		{
			_summaryLabel.Text = "Not checked.";
			MessageBox.Show(this, failure, "DrawCheck", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
			return;
		}
		_folderRun = run;
		_version = version;
		_checkedAt = DateTime.Now;
		SetSummary(run.SummaryText, run.ErrorCount, run.UnverifiableCount);
		_infoLabel.Text = run.Folder + (run.IncludeSubfolders ? " (with subfolders)" : "") + "   |   " + run.TimeText + "   |   " + version + "   |   " + _checkedAt.ToString("yyyy-MM-dd HH:mm");
		_table.BeginUpdate();
		foreach (DrawingRun drawing in run.Drawings)
		{
			ListViewItem listViewItem = new ListViewItem(drawing.RelativePath, drawing.Status.ToString())
			{
				Tag = drawing
			};
			listViewItem.SubItems.Add(StatusWord(drawing.Status));
			listViewItem.SubItems.Add(drawing.ErrorCount.ToString());
			listViewItem.SubItems.Add(drawing.UnverifiableCount.ToString());
			listViewItem.SubItems.Add(drawing.RulesInError);
			listViewItem.ToolTipText = "Double-click to open it in SOLIDWORKS";
			_table.Items.Add(listViewItem);
		}
		_table.EndUpdate();
		if (_table.Items.Count > 0)
		{
			_table.Items[0].Selected = true;
		}
		_exportButton.Enabled = true;
		if (run.SafetyIssues.Count == 0)
		{
			_status.Text = "Read-only check OK: no document left open by DrawCheck, no drawing marked as needing to be saved.";
			return;
		}
		_status.Text = "Read-only check: " + run.SafetyIssues.Count + " problem(s), see the message.";
		MessageBox.Show(this, string.Join(System.Environment.NewLine, run.SafetyIssues), "DrawCheck - read-only check", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
	}

	private void ShowSelectedDrawing()
	{
		if (_table.SelectedItems.Count != 0)
		{
			DrawingRun drawingRun = (DrawingRun)_table.SelectedItems[0].Tag;
			if (drawingRun.Report != null)
			{
				FillTree(drawingRun.Report);
				return;
			}
			_tree.Nodes.Clear();
			_tree.Nodes.Add(new TreeNode("Not checked: " + drawingRun.FailReason)
			{
				ImageKey = CheckStatus.Unverifiable.ToString(),
				SelectedImageKey = CheckStatus.Unverifiable.ToString()
			});
		}
	}

	private void OpenSelectedDrawing()
	{
		if (_table.SelectedItems.Count == 0)
		{
			return;
		}
		DrawingRun drawingRun = (DrawingRun)_table.SelectedItems[0].Tag;
		try
		{
			string error;
			ISldWorks sldWorks = SwConnection.TryGetRunning(out error);
			if (sldWorks == null)
			{
				_status.Text = error;
				return;
			}
			IModelDoc2 modelDoc = sldWorks.GetOpenDocumentByName(drawingRun.Path) as IModelDoc2;
			if (modelDoc == null)
			{
				int Errors = 0;
				int Warnings = 0;
				modelDoc = sldWorks.OpenDoc6(drawingRun.Path, (int)swDocumentTypes_e.swDocDRAWING, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref Errors, ref Warnings);
				if (modelDoc == null)
				{
					_status.Text = "SOLIDWORKS could not open " + drawingRun.RelativePath + ": " + FolderCheck.LoadErrorText(Errors);
					return;
				}
			}
			int Errors2 = 0;
			sldWorks.ActivateDoc3(modelDoc.GetTitle(), UseUserPreferences: false, 1, ref Errors2);
			_status.Text = "Opened in SOLIDWORKS: " + drawingRun.RelativePath + ". Use \"Check active drawing\" to select its items.";
		}
		catch (Exception ex) when (ex is COMException || ex is InvalidComObjectException)
		{
			_status.Text = "SOLIDWORKS did not open the drawing (" + ex.Message + ").";
		}
	}

	private void SetRunning(bool running, int total)
	{
		_checkButton.Enabled = !running && _config != null;
		_folderButton.Enabled = !running && _config != null;
		_subfolders.Enabled = !running;
		_exportButton.Enabled = false;
		_progressPanel.Visible = running;
		_cancelButton.Enabled = running;
		if (running)
		{
			_progressBar.Maximum = Math.Max(total, 1);
			_progressBar.Value = 0;
			_progressLabel.Text = "Starting...";
		}
	}

	private void OnClosing(object sender, FormClosingEventArgs e)
	{
		if (_worker != null)
		{
			e.Cancel = true;
			MessageBox.Show(this, "A folder check is running. Click Cancel and wait for the current drawing to finish, then close DrawCheck.", "DrawCheck", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
		}
	}

	private void ClearResults(bool folderMode)
	{
		_tree.Nodes.Clear();
		_table.Items.Clear();
		_report = null;
		_drawing = null;
		_folderRun = null;
		_exportButton.Enabled = false;
		_split.Panel1Collapsed = !folderMode;
		_summaryLabel.ForeColor = SystemColors.ControlText;
		_infoLabel.Text = string.Empty;
		_status.Text = string.Empty;
	}

	private void SetSummary(string text, int errors, int unverifiable)
	{
		_summaryLabel.Text = text;
		_summaryLabel.ForeColor = ((errors > 0) ? Red : ((unverifiable > 0) ? Orange : Green));
	}

	private void FillTree(CheckReport report)
	{
		_tree.BeginUpdate();
		_tree.Nodes.Clear();
		foreach (RuleResult result in report.Results)
		{
			int num = result.Items.Count((CheckItem i) => i.Status == CheckStatus.Error);
			int num2 = result.Items.Count((CheckItem i) => i.Status == CheckStatus.Unverifiable);
			string text = ((num > 0 || num2 > 0) ? ("  (" + num + ((num == 1) ? " error" : " errors") + ", " + num2 + " unverifiable)") : string.Empty);
			TreeNode treeNode = new TreeNode(result.RuleId + "   " + result.Title + "  -  " + HtmlReport.StatusText(result.Status) + text)
			{
				ImageKey = result.Status.ToString(),
				SelectedImageKey = result.Status.ToString(),
				NodeFont = new Font(_tree.Font, FontStyle.Bold)
			};
			foreach (CheckItem item in result.Items)
			{
				treeNode.Nodes.Add(new TreeNode(item.Message + WhereText(item))
				{
					ImageKey = item.Status.ToString(),
					SelectedImageKey = item.Status.ToString(),
					Tag = item,
					ToolTipText = ((_drawing != null && (item.TargetSheet != null || item.Annotation != null)) ? "Double-click to show it in SOLIDWORKS" : null)
				});
			}
			_tree.Nodes.Add(treeNode);
		}
		_tree.ExpandAll();
		_tree.EndUpdate();
		if (_tree.Nodes.Count > 0)
		{
			_tree.Nodes[0].EnsureVisible();
		}
	}

	private static string WhereText(CheckItem item)
	{
		if (item.Sheet == null)
		{
			return string.Empty;
		}
		return "   [sheet " + item.Sheet + ((item.View != null) ? (", view " + item.View) : string.Empty) + "]";
	}

	private static string StatusWord(CheckStatus status)
	{
		return status switch
		{
			CheckStatus.Ok => "OK", 
			CheckStatus.Error => "Errors", 
			_ => "Unverifiable", 
		};
	}

	private void ShowInSolidWorks(TreeNode node)
	{
		if (node.Tag is CheckItem item)
		{
			if (_drawing == null)
			{
				_status.Text = "Double-click the drawing in the table to open it, then use \"Check active drawing\" to select its items.";
				return;
			}
			Selection.Show(_app, _drawing, item, out var message);
			_status.Text = message;
		}
	}

	private void ExportReport()
	{
		if (_folderRun != null)
		{
			ExportFolder();
		}
		else if (_report != null)
		{
			ExportDrawing();
		}
	}

	private void ExportDrawing()
	{
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(_report.DrawingTitle);
		string text = AskFile(fileNameWithoutExtension, string.IsNullOrEmpty(_report.DrawingPath) ? null : Path.GetDirectoryName(_report.DrawingPath));
		if (text != null && Save(text, HtmlReport.Build(_report, _version, _checkedAt), withBom: false))
		{
			_status.Text = "Report saved: " + text;
		}
	}

	private void ExportFolder()
	{
		string name = new DirectoryInfo(_folderRun.Folder).Name;
		string text = AskFile(name, _folderRun.Folder);
		if (text != null)
		{
			string text2 = Path.ChangeExtension(text, ".csv");
			if (Save(text, HtmlReport.BuildFolder(_folderRun, _version, _checkedAt), withBom: false) && Save(text2, FolderCsv.Build(_folderRun), withBom: true))
			{
				_status.Text = "Reports saved: " + text + " and " + Path.GetFileName(text2);
			}
		}
	}

	private string AskFile(string baseName, string folder)
	{
		using SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Filter = "HTML report (*.html)|*.html",
			FileName = baseName + "_DrawCheck_" + _checkedAt.ToString("yyyyMMdd-HHmm") + ".html",
			InitialDirectory = folder
		};
		return (saveFileDialog.ShowDialog(this) == DialogResult.OK) ? saveFileDialog.FileName : null;
	}

	private bool Save(string file, string content, bool withBom)
	{
		try
		{
			File.WriteAllText(file, content, new UTF8Encoding(withBom));
			return true;
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			MessageBox.Show(this, "The report could not be saved: " + ex.Message, "DrawCheck", MessageBoxButtons.OK, MessageBoxIcon.Hand);
			return false;
		}
	}

	private static Bitmap Dot(Color color)
	{
		Bitmap bitmap = new Bitmap(16, 16);
		using Graphics graphics = Graphics.FromImage(bitmap);
		using SolidBrush brush = new SolidBrush(color);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.FillEllipse(brush, 2, 2, 12, 12);
		return bitmap;
	}
}
