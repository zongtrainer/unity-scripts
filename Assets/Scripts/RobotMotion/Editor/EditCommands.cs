using System.Collections.Generic;
using SmartTeaching.RobotMotion.Presets;

namespace SmartTeaching.RobotMotion.Editor
{
    /// <summary>
    /// Base class for edit commands
    /// </summary>
    public abstract class EditCommand
    {
        protected EditableMotion motion;
        
        public EditCommand(EditableMotion motion)
        {
            this.motion = motion;
        }
        
        public abstract void Execute();
        public abstract void Undo();
    }
    
    /// <summary>
    /// Remove keyframe command
    /// </summary>
    public class RemoveKeyframeCommand : EditCommand
    {
        private int index;
        private MotionKeyframe removedKeyframe;
        
        public RemoveKeyframeCommand(EditableMotion motion, int index)
            : base(motion)
        {
            this.index = index;
        }
        
        public override void Execute()
        {
            if (index >= 0 && index < motion.keyframes.Count)
            {
                removedKeyframe = motion.keyframes[index];
                motion.RemoveKeyframe(index);
            }
        }
        
        public override void Undo()
        {
            if (removedKeyframe != null)
            {
                motion.AddKeyframe(removedKeyframe);
            }
        }
    }
    
    /// <summary>
    /// Add keyframe command
    /// </summary>
    public class AddKeyframeCommand : EditCommand
    {
        private MotionKeyframe keyframe;
        private int insertedIndex;
        
        public AddKeyframeCommand(EditableMotion motion, MotionKeyframe keyframe)
            : base(motion)
        {
            this.keyframe = keyframe;
        }
        
        public override void Execute()
        {
            motion.AddKeyframe(keyframe);
            
            // Find the inserted index
            var keyframes = motion.GetAllKeyframes();
            for (int i = 0; i < keyframes.Count; i++)
            {
                if (keyframes[i] == keyframe)
                {
                    insertedIndex = i;
                    break;
                }
            }
        }
        
        public override void Undo()
        {
            motion.RemoveKeyframe(insertedIndex);
        }
    }
    
    /// <summary>
    /// Delete keyframe command
    /// </summary>
    public class DeleteKeyframeCommand : EditCommand
    {
        private int index;
        private MotionKeyframe deletedKeyframe;
        
        public DeleteKeyframeCommand(EditableMotion motion, int index)
            : base(motion)
        {
            this.index = index;
            this.deletedKeyframe = motion.GetKeyframe(index).Clone();
        }
        
        public override void Execute()
        {
            motion.RemoveKeyframe(index);
        }
        
        public override void Undo()
        {
            motion.AddKeyframe(deletedKeyframe);
        }
    }
    
    /// <summary>
    /// Update keyframe command
    /// </summary>
    public class UpdateKeyframeCommand : EditCommand
    {
        private int index;
        private MotionKeyframe newKeyframe;
        private MotionKeyframe oldKeyframe;
        
        public UpdateKeyframeCommand(EditableMotion motion, int index, MotionKeyframe newKeyframe)
            : base(motion)
        {
            this.index = index;
            this.newKeyframe = newKeyframe.Clone();
            this.oldKeyframe = motion.GetKeyframe(index).Clone();
        }
        
        public override void Execute()
        {
            motion.UpdateKeyframe(index, newKeyframe);
        }
        
        public override void Undo()
        {
            motion.UpdateKeyframe(index, oldKeyframe);
        }
    }
    
    /// <summary>
    /// Move keyframe command
    /// </summary>
    public class MoveKeyframeCommand : EditCommand
    {
        private int index;
        private float newTime;
        private float oldTime;
        
        public MoveKeyframeCommand(EditableMotion motion, int index, float newTime)
            : base(motion)
        {
            this.index = index;
            this.newTime = newTime;
            this.oldTime = motion.GetKeyframe(index).time;
        }
        
        public override void Execute()
        {
            var keyframe = motion.GetKeyframe(index);
            keyframe.time = newTime;
            motion.UpdateKeyframe(index, keyframe);
        }
        
        public override void Undo()
        {
            var keyframe = motion.GetKeyframe(index);
            keyframe.time = oldTime;
            motion.UpdateKeyframe(index, keyframe);
        }
    }
    
    /// <summary>
    /// Replace all keyframes command
    /// </summary>
    public class ReplaceKeyframesCommand : EditCommand
    {
        private List<MotionKeyframe> newKeyframes;
        private List<MotionKeyframe> oldKeyframes;
        
        public ReplaceKeyframesCommand(EditableMotion motion, List<MotionKeyframe> newKeyframes)
            : base(motion)
        {
            this.newKeyframes = new List<MotionKeyframe>(newKeyframes);
            this.oldKeyframes = new List<MotionKeyframe>(motion.GetAllKeyframes());
        }
        
        public override void Execute()
        {
            motion.ReplaceKeyframes(newKeyframes);
        }
        
        public override void Undo()
        {
            motion.ReplaceKeyframes(oldKeyframes);
        }
    }
    
    /// <summary>
    /// Scale time command
    /// </summary>
    public class ScaleTimeCommand : EditCommand
    {
        private float factor;
        private List<MotionKeyframe> originalKeyframes;
        
        public ScaleTimeCommand(EditableMotion motion, float factor)
            : base(motion)
        {
            this.factor = factor;
            this.originalKeyframes = new List<MotionKeyframe>(motion.GetAllKeyframes());
        }
        
        public override void Execute()
        {
            var keyframes = motion.GetAllKeyframes();
            foreach (var kf in keyframes)
            {
                kf.time *= factor;
            }
            motion.ReplaceKeyframes(keyframes);
        }
        
        public override void Undo()
        {
            motion.ReplaceKeyframes(originalKeyframes);
        }
    }
    
    /// <summary>
    /// Reverse motion command
    /// </summary>
    public class ReverseMotionCommand : EditCommand
    {
        public ReverseMotionCommand(EditableMotion motion) : base(motion) { }
        
        public override void Execute()
        {
            var keyframes = motion.GetAllKeyframes();
            float duration = keyframes[keyframes.Count - 1].time;
            
            foreach (var kf in keyframes)
            {
                kf.time = duration - kf.time;
            }
            
            keyframes.Reverse();
            motion.ReplaceKeyframes(keyframes);
        }
        
        public override void Undo()
        {
            Execute(); // Reversing twice returns to original
        }
    }
}