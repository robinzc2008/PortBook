using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

public partial class PortBook {
    sealed class PendingEdits {
        readonly Window dialog;
        readonly List<Func<bool>> changes=new List<Func<bool>>();
        bool completed;
        internal Func<bool> ConfirmDiscard;
        internal PendingEdits(Window window,params Control[] fields){
            dialog=window;
            foreach(var field in fields)Watch(field);
            ConfirmDiscard=()=>MessageBox.Show(dialog,"还有未保存的修改。要放弃修改并关闭窗口吗？\n选择「否」可继续编辑。",
                "PortBook · 未保存的修改",MessageBoxButton.YesNo,MessageBoxImage.Question,
                MessageBoxResult.No)==MessageBoxResult.Yes;
            dialog.Closing+=(s,a)=>{
                if(Covered(dialog)){a.Cancel=true;return;}
                if(!a.Cancel&&dialog.IsLoaded&&!completed&&Changed&&!ConfirmDiscard())a.Cancel=true;
            };
        }
        internal bool Changed {get{return changes.Any(test=>test());}}
        internal void Watch(Control field){
            var text=field as TextBox;
            if(text!=null){var before=text.Text;changes.Add(()=>text.Text!=before);return;}
            var choice=field as ComboBox;
            if(choice!=null){int before=choice.SelectedIndex;changes.Add(()=>choice.SelectedIndex!=before);return;}
            var toggle=field as CheckBox;
            if(toggle!=null){var before=toggle.IsChecked;changes.Add(()=>toggle.IsChecked!=before);return;}
            var password=field as PasswordBox;
            if(password!=null){
                // These fields always open blank. Never snapshot a credential to detect changes.
                changes.Add(()=>{using(var value=password.SecurePassword)return value.Length!=0;});return;
            }
            throw new ArgumentException("Unsupported editor control");
        }
        internal void Finish(bool switchForm=false){
            completed=true;
            if(switchForm)dialog.DialogResult=true;
            else dialog.Close();
        }
    }
}
