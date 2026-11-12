using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBay.Inspiration {
 public sealed class InspirationPanel : MonoBehaviour {
  [Serializable] public sealed class Row { public InspirationDefinition definition; public Text title,description,status; public Button complete; }
  public GameObject panel;
  public Row[] rows;
  public event Action Opened,Closed;
  public bool IsOpen=>panel && panel.activeSelf;
  string scope;
  public void Bind(string profile,string island,int plan){scope=Digest((profile??"")+"\n"+(island??"")+"\n"+plan);Close();Refresh();}
  public void Unbind(){Close();scope=null;}
  public void Open(){if(string.IsNullOrEmpty(scope) || !panel || IsOpen)return;Refresh();panel.SetActive(true);Opened?.Invoke();}
  public void Close(){if(!IsOpen)return;panel.SetActive(false);Closed?.Invoke();}
  public bool IsCompleted(string id)=>!string.IsNullOrEmpty(scope) && !string.IsNullOrEmpty(id) && PlayerPrefs.GetInt(Key(id),0)==1;
  public void Complete(int index){if(rows==null || index<0 || index>=rows.Length || rows[index]?.definition==null || string.IsNullOrEmpty(scope))return;var id=rows[index].definition.id;if(string.IsNullOrWhiteSpace(id))return;PlayerPrefs.SetInt(Key(id),1);PlayerPrefs.Save();Refresh();}
  public void CompleteById(string id){if(rows==null)return;for(int i=0;i<rows.Length;i++)if(rows[i]?.definition && rows[i].definition.id==id){Complete(i);return;}}
  void Refresh(){if(rows==null)return;foreach(var row in rows){if(row?.definition==null)continue;var d=row.definition;bool done=IsCompleted(d.id);if(row.title)row.title.text=d.title;if(row.description)row.description.text=d.description;if(row.status)row.status.text=done?"已完成":"未完成";if(row.complete)row.complete.interactable=!string.IsNullOrEmpty(scope);}}
  string Key(string id)=>"coral-inspiration-"+scope+"-"+Digest(id);
  static string Digest(string value){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","");}
 }
}
