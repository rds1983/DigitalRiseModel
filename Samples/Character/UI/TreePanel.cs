using DigitalRiseModel.Animation;
using Microsoft.Xna.Framework;
using Myra.Graphics2D.UI;

namespace Character.UI
{
	/// <summary>
	/// Shows the animation tree that is currently playing: one row per node, each with the node's
	/// name and a progress bar showing how far that node has progressed. The structure is rebuilt
	/// when the tree changes, and the bars are updated every frame. Myra's designer cannot create
	/// a <see cref="TreeView"/>, so the widget is built here in code.
	/// </summary>
	public partial class TreePanel
	{
		private const int TreeWidth = 200;
		private const int RowHeight = 40;

		/// <summary>
		/// One row of the tree view: the node's name above its progress bar. Kept so the bar can be
		/// updated cheaply each frame.
		/// </summary>
		private sealed class Row
		{
			public Row(string name, float duration)
			{
				Duration = duration;

				Progress = new HorizontalProgressBar
				{
					Minimum = 0f,
					Maximum = 1f,
					Filler = new Myra.Graphics2D.Brushes.SolidBrush(Color.White)
				};

				var content = new VerticalStackPanel { Spacing = 2, Width = TreeWidth };
				content.Widgets.Add(new Label { Text = name, TextColor = Color.White });
				content.Widgets.Add(Progress);

				Content = content;
			}

			public Widget Content { get; }

			public HorizontalProgressBar Progress { get; }

			public float Duration { get; }

			/// <summary>Sets the progress bar from a time within this row's node.</summary>
			public void SetTime(TimeSpan time)
			{
				Progress.Value = Duration > 0f
					? Math.Clamp((float)time.TotalSeconds / Duration, 0f, 1f)
					: 0f;
			}
		}

		private readonly List<Row> _rows = [];
		private TreeView? _tree;
		private AnimationTreeNode? _treeRoot;

		public TreePanel()
		{
			BuildUI();
		}

		/// <summary>
		/// Shows the given tree, rebuilding the rows only when the tree actually changes. Call it
		/// every frame with the controller's <see cref="AnimationController.CurrentTree"/>; during a
		/// crossfade that is the blend, so the outgoing and incoming layers appear side by side.
		/// </summary>
		/// <param name="tree">The tree to display, or <see langword="null"/> when nothing plays.</param>
		public void UpdateTree(AnimationTreeNode? tree)
		{
			if (!ReferenceEquals(tree, _treeRoot))
			{
				Rebuild(tree);
			}
		}

		/// <summary>
		/// Sets each row's progress bar from its node's own progress. Layers are sampled at their mapped
		/// time, so a looping or offset layer shows where inside its clip it is.
		/// </summary>
		/// <param name="tree">The tree whose progress to show, matching the last <see cref="UpdateTree"/> call.</param>
		/// <param name="time">The controller's time within the tree.</param>
		public void SetTime(AnimationTreeNode? tree, TimeSpan time)
		{
			if (tree is null || !ReferenceEquals(tree, _treeRoot))
			{
				return;
			}

			int index = 0;
			SetTime(tree, time, ref index);
		}

		private void SetTime(AnimationTreeNode node, TimeSpan time, ref int index)
		{
			if (index >= _rows.Count)
			{
				return;
			}

			_rows[index++].SetTime(time);

			if (node is AnimationBlendNode blend)
			{
				for (int i = 0; i < blend.LayersCount; i++)
				{
					AnimationBlendLayer layer = blend.GetLayer(i);
					SetTime(layer.Node, layer.MapTime(time), ref index);
				}
			}
		}

		private void Rebuild(AnimationTreeNode? tree)
		{
			_treeRoot = tree;
			_rows.Clear();

			if (_tree is not null)
			{
				Widgets.Remove(_tree);
				_tree = null;
			}

			if (tree is null)
			{
				_emptyLabel.Visible = true;
				return;
			}

			_emptyLabel.Visible = false;
			_tree = new TreeView { Width = TreeWidth };
			AddNode(_tree, tree);

			// The tree view does not measure its children, so size it from the row count before
			// adding it, so the panel measures the correct height and the last row stays inside.
			// The extra pixels cover the row's own padding and the tree's border.
			_tree.Height = (_rows.Count * (RowHeight + 4)) + 12;

			Widgets.Add(_tree);
		}

		/// <summary>
		/// Adds a row for <paramref name="node"/> and, for a blend, a row for each layer under it.
		/// Rows are appended in the same order <see cref="SetTime(AnimationTreeNode, TimeSpan, ref int)"/>
		/// walks the tree, so bars line up with their nodes.
		/// </summary>
		private void AddNode(ITreeViewNode parent, AnimationTreeNode node)
		{
			var row = new Row(GetLabel(node), node.Duration);
			_rows.Add(row);

			TreeViewNode treeNode = parent.AddSubNode(row.Content);
			treeNode.IsExpanded = true;

			if (node is AnimationBlendNode blend)
			{
				for (int i = 0; i < blend.LayersCount; i++)
				{
					AddNode(treeNode, blend.GetLayer(i).Node);
				}
			}
		}

		/// <summary>
		/// Gets the label to show for a node: its clip's name for a clip, or "Blend" for a blend.
		/// The animation tree carries no names, so the panel derives the label from the node type.
		/// </summary>
		private static string GetLabel(AnimationTreeNode node)
		{
			return node is AnimationClipNode clip ? clip.Clip.Name : "Blend";
		}
	}
}
