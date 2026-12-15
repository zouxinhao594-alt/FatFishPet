param([switch]$Device,[switch]$SkipASR,[switch]$VoicePlayback)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Windows.Forms
$exe=[Reflection.Assembly]::LoadFrom((Resolve-Path FatFishPet.exe))
$t=$exe.GetType('Pet');$f=[Reflection.BindingFlags]'NonPublic,Instance,Public,DeclaredOnly'
$w=[Activator]::CreateInstance($t)
function callPet([string]$name,[object[]]$params=@()) {$t.GetMethod($name,$f).Invoke($w,$params)}
function field($name){$t.GetField($name,$f).GetValue($w)}
function check($ok,$msg){if(!$ok){throw $msg}}
function windowPixels($window){
  $width=[int][Math]::Ceiling($window.ActualWidth);$height=[int][Math]::Ceiling($window.ActualHeight)
  $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new($width,$height,96,96,[Windows.Media.PixelFormats]::Pbgra32)
  $bmp.Render($window)
  $pixels=[byte[]]::new($width*$height*4);$bmp.CopyPixels($pixels,$width*4,0)
  return ,$pixels
}
function smokeCoverage($overlay){
  $target=$overlay.AdornedElement;$window=[Windows.Window]::GetWindow($target)
  $width=[int][Math]::Ceiling($window.ActualWidth)
  $center=$target.TranslatePoint([Windows.Point]::new($target.ActualWidth/2,$target.ActualHeight/2),$window)
  $offset=[int]([Math]::Min($target.ActualWidth,$target.ActualHeight)*.16)
  $covered=windowPixels $window
  try{$overlay.Opacity=0;$empty=windowPixels $window}finally{$overlay.Opacity=1}
  foreach($dy in (-$offset),0,$offset){
    foreach($dx in (-$offset),0,$offset){
      $k=(([int]$center.Y+$dy)*$width+[int]$center.X+$dx)*4
      $delta=0
      foreach($channel in 0..3){$delta+=[Math]::Abs([int]$covered[$k+$channel]-$empty[$k+$channel])}
      if($covered[$k+3] -lt 245 -or $delta -lt 5){throw "missing smoke on $($window.Title) at ($dx,$dy), alpha $($covered[$k+3]), difference $delta"}
    }
  }
  return $true
}
try{
  $flags=[Reflection.BindingFlags]'NonPublic,Static'
  $serializer=$t.GetField('json',$flags).GetValue($null)
  $pt=$exe.GetType('Pet+Prefs')
  $upgraded=$serializer.Deserialize('{"size":204,"clickSounds":true}',$pt)
  check ($upgraded.skin -eq 'claude' -and $upgraded.fabric -and $upgraded.voiceReplies) 'legacy prefs'
  $upgraded.skin='classic';$roundtrip=$serializer.Deserialize($serializer.Serialize($upgraded),$pt)
  check ($roundtrip.skin -eq 'classic' -and $roundtrip.size -eq 204) 'skin persistence'
  $ui=$t.GetMethod('MakeHandoff',$flags).Invoke($null,@($PSScriptRoot))
  check ($ui.Title -match '反重力接手' -and $ui.Content.Children[3].Children.Count -eq 4) 'handoff window'
  Write-Output 'PASS old settings migration, skin persistence, handoff window controls'
  $prefs=field 'prefs'
  check ($null -eq (field mic)) 'mic started without user gesture'
  $speechType=$exe.GetType('SpeechActivity')
  $noise=[Activator]::CreateInstance($speechType)
  foreach($i in 1..48){$noise.Observe(.012,$i*50)}
  $noise.Observe(.35,2450)
  $noise.Observe(.012,2500)
  check ($noise.LastSpeechMs -lt 0) 'steady noise or single click armed speech'
  foreach($i in 51..60){$noise.Observe(.075,$i*50)}
  check ($noise.LastSpeechMs -eq 3000 -and !$noise.AtEnd(3800)) 'speech amid background noise'
  $quiet=[Activator]::CreateInstance($speechType)
  foreach($i in 1..6){$quiet.Observe(.0009,$i*50)}
  foreach($i in 7..16){$quiet.Observe(.0045,$i*50)}
  check ($quiet.LastSpeechMs -eq 800 -and $quiet.AtEnd(1700)) 'quiet speaker'
  foreach($i in 17..27){$quiet.Observe(.001,$i*50)}
  foreach($i in 28..34){$quiet.Observe(.0045,$i*50)}
  check (!$quiet.AtEnd(2700) -and $quiet.AtEnd(2950)) 'mid-sentence pause should allow more thinking time'
  Write-Output 'PASS quiet speech, fan noise, click rejection and adaptive pause'
  $walkType=$exe.GetType('WalkPath')
  $from=[Windows.Point]::new(200,180)
  foreach($size in 148,204,268){
    foreach($to in @([Windows.Point]::new(450,180),[Windows.Point]::new(12,180),[Windows.Point]::new(200,40),[Windows.Point]::new(310,365),[Windows.Point]::new(160,88),[Windows.Point]::new(200.1,180),$from)){
      $walk=[Activator]::CreateInstance($walkType,@($from,$to,[double]138,[int]$size))
      $vector=$to-$from
      $frameCount=0
      $last=0
      do{
        $dt=if($frameCount%17 -eq 2){.10}else{1/60}
        $walk.Advance($dt,$size)
        $p=$walk.Position
        $along=$p-$from
        check ([math]::Abs($along.X*$vector.Y-$along.Y*$vector.X) -lt .0001) 'walk deviated from path'
        check ($walk.Distance -ge $last -and $walk.Distance -le $vector.Length+.0001) 'walk overshoot or reversal'
        $last=$walk.Distance
        $frameCount++
      }while(!$walk.Done -and $frameCount -lt 1200)
      check ($walk.Done -and $p.Equals($to) -and !$walk.Pose.Active) 'walk destination or cleanup'
    }
  }
  $target=[Windows.Point]::new(470,180)
  foreach($fps in 30,60,120){
    $walk=[Activator]::CreateInstance($walkType,@($from,$target,[double]122,204))
    for($i=0;$i -lt $fps;$i++){$walk.Advance((1.0/$fps),204)}
    if($fps -eq 30){$reference=$walk.Pose;$atOne=$walk.Distance}
    check ([math]::Abs($walk.Distance-$atOne) -lt .001 -and [math]::Abs($walk.Pose.LeftX-$reference.LeftX) -lt .001) 'frame rate changes stride'
  }
  $walk=[Activator]::CreateInstance($walkType,@($from,$target,[double]122,204))
  $walk.Advance(.1,204)
  $initial=$walk.Distance
  $walk.Advance(.9,204)
  $cruise=$walk.Distance
  $walk.Advance(.1,204)
  check ($walk.Distance-$cruise -gt $initial*2) 'walk did not accelerate'
  $walk.Advance(($walk.Duration-1.2),204)
  check ([math]::Abs(270-$walk.Distance-$initial) -lt .001) 'walk did not brake'
  Write-Output 'PASS short, zero, diagonal and horizontal routes, three sizes, acceleration, braking and 30/60/120 FPS'
  $outfits=field outfits
  $expected=@('classic','claude','blossom','rain','astral','berry','captain','garden','snow','beat')
  check ((Compare-Object $expected $outfits.Id).Count -eq 0 -and $outfits.Count -eq 10) 'outfit catalog'
  foreach($outfit in $outfits){
    $skin=$outfit.Id
    callPet 'SetSkin' @($skin,$false)
    check ([object]::ReferenceEquals((field sprites)[4],$outfit.Frames[4])) "skin selection $skin"
    for($id=0;$id -lt 16;$id++){
      callPet 'DrawRig' @([double]($id+1),[int]$id)
      $bmp=(field pet).Source
      check ($bmp.PixelWidth -gt 100 -and $bmp.PixelHeight -gt 100) "missing pose $skin $id"
    }
    $cache=field rigCache
    check ($cache.Count -eq 16) "pose cache $skin"
    $frame=$cache[[int]4]
    $frame.Draw(0,0,0,0);$image=$frame.Image;$stride=$image.PixelWidth*4
    $sample=[int[]]::new($image.PixelHeight*$image.PixelWidth);$image.CopyPixels($sample,$stride,0)
    $frame.Draw(12,-7,0,0);$hair=$sample.Clone();$image.CopyPixels($hair,$stride,0)
    $frame.Draw(0,0,9,-8);$cloth=$sample.Clone();$image.CopyPixels($cloth,$stride,0)
    $frame.DrawWalking($skin,$reference,204,$null,$null)
    $feet=$sample.Clone();$image.CopyPixels($feet,$stride,0)
    $different=0
    for($j=[int]($feet.Length*.80);$j -lt $feet.Length;$j++){
      if($sample[$j] -ne $feet[$j]){$different++}
    }
    check ($different -gt 75) "feet did not move with fabric disabled $skin"
    $movedHair=0;$movedCloth=0;$face=0;$fixedFace=0
    for($i=0;$i -lt $sample.Length;$i++){
      if($sample[$i] -ne $hair[$i]){$movedHair++};if($sample[$i] -ne $cloth[$i]){$movedCloth++}
      $x=($i % $image.PixelWidth)/$image.PixelWidth;$y=[math]::Floor($i/$image.PixelWidth)/$image.PixelHeight
      if($x -gt .43 -and $x -lt .57 -and $y -gt .36 -and $y -lt .44 -and ($sample[$i] -band -16777216) -ne 0){
        $face++;if($hair[$i] -eq $sample[$i] -and $cloth[$i] -eq $sample[$i]){$fixedFace++}
      }
    }
    check ($movedHair -gt 150 -and $movedCloth -gt 150 -and $face -gt 80 -and $fixedFace -eq $face) "deformation $skin"
    Write-Output "$skin / 16 poses / hair $movedHair / hem $movedCloth / face unchanged $fixedFace of $face"
  }
  $a=field 'strands';$b=field 'hems'
  foreach($direction in 0,1){
    $a.Reset();$b.Reset()
    foreach($i in 1..6){$a.Step(1/60,14*(1-$direction),0);$b.Step(1/60,14*$direction,0)}
    if($direction){check ($b.X -gt .1 -and $a.X -eq 0) 'hem isolation'}
    else{check ($a.X -gt .1 -and $b.X -eq 0) 'hair isolation'}
    foreach($i in 1..180){$a.Step(1/60,0,0);$b.Step(1/60,0,0)}
    check ([math]::Abs($a.X)+[math]::Abs($b.X) -lt .001) 'spring settling'
  }
  $prefs.fabric=$false;callPet ResetRig;callPet DrawRig @([double]20,[int]4)
  check ([object]::ReferenceEquals((field pet).Source,(field sprites)[4])) 'physics off'
  callPet BuildMenu
  $labels=(field menu).Items | ForEach-Object Text
  check (($labels -contains '换装') -and ($labels -contains '用反重力接手项目')) 'missing menus'
  $trayEntry=(field menu).Items | Where-Object Text -eq '衣橱'
  check ($null -ne $trayEntry) 'missing wardrobe in tray'
  $traySkins=(field menu).Items | Where-Object Text -eq '换装'
  check ($traySkins.DropDownItems.Count -eq $outfits.Count) 'tray outfit count'
  $settingsField=$t.GetField('settings',$flags)
  $savedPath=$settingsField.GetValue($null)
  $testPath=Join-Path ([IO.Path]::GetTempPath()) ('wardrobe-'+[Guid]::NewGuid()+'.json')
  $settingsField.SetValue($null,$testPath)
  try{
    $prefs.life=$false
    $prefs.idle=$false
    $trayEntry.PerformClick()
    $room=field wardrobe
    check ($room.IsVisible -and $w.IsVisible) 'open wardrobe from tray'
    $trayEntry.PerformClick()
    check ([object]::ReferenceEquals((field wardrobe),$room)) 'duplicate wardrobe'
    $body=$room.Content.Content
    $selector=$body.Children[0].Children[0]
    $cards=$body.Children[1].Children
    check ($cards.Count -eq $outfits.Count) 'card count'
    $prefs.effects=$true
    foreach($mode in 0,1,2){
      $selector.SelectedIndex=$mode
      for($i=0;$i -lt $outfits.Count;$i++){
        $pose=@(4,1,12)[$mode]
        check ([object]::ReferenceEquals($cards[$i].Content.Child.Children[0].Source,$outfits[$i].Frames[$pose])) "preview $i $pose"
      }
    }
    check ((field outfitEffects).Count -eq 0) 'preview should be quiet'
    for($i=0;$i -lt $outfits.Count;$i++){
      $skin=$outfits[$i].Id
      $outgoing=field visibleOutfit
      $cards[$i].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
      check ($prefs.skin -eq $skin -and [Windows.Automation.AutomationProperties]::GetName($cards[$i]) -match '已穿戴') 'active outfit'
      $worn=@($cards | Where-Object {[Windows.Automation.AutomationProperties]::GetName($_) -match '已穿戴'})
      check ($worn.Count -eq 1) 'exactly one worn outfit'
      check ((Get-Content -Encoding UTF8 -Raw -LiteralPath $testPath|ConvertFrom-Json).skin -eq $skin) 'saved selection'
      $active=(field outfitEffects)
      check ($active.Count -eq 2) 'desktop and card overlays; no stacking on fast changes'
      check ([object]::ReferenceEquals($active[0].AdornedElement,(field pet))) 'effect follows desktop sprite'
      check ([object]::ReferenceEquals($active[1].AdornedElement,$cards[$i].Portrait)) 'effect follows selected portrait'
      $firstOverlay=$active[0]
      $bodyStart=field changeStarted
      $rangesSeen=@{}
      foreach($age in .09,.21,.45,.75,.999,1.001,1.38,1.67,1.94,2.09,2.23){
        $owner=if($age -lt 1){$outgoing}else{$outfits[$i]}
        $time=[double]($bodyStart+$age)
        $sprite=callPet Frame @($time)
        callPet DrawRig @($time,[int]$sprite)
        if($age -in .09,.45,1.67,2.09){
          $range=if($age -lt .2){0}elseif($age -lt 1){1}elseif($age -lt 2){2}else{3}
          check ($sprite -ge 20+6*$range -and $sprite -lt 26+6*$range) "transition row at $age $skin"
          $art=$owner.TransitionFrames[$sprite-20];$rangesSeen[$range]=$true
        }else{
          $pose=if($age -lt .3){16}elseif($age -lt 1){17}elseif($age -lt 1.4){18}elseif($age -lt 2){19}else{4}
          check ($sprite -eq $pose) "anchor pose at $age $skin"
          $art=if($pose -eq 4){$owner.Frames[4]}else{$owner.DressingFrames[$pose-16]}
        }
        check ([object]::ReferenceEquals((field visibleOutfit),$owner)) "garment at $age $skin"
        check ([object]::ReferenceEquals((field pet).Source,$art) -and [object]::ReferenceEquals($cards[$i].Portrait.Source,$art)) "synchronized hands at $age $skin"
        $opacity=(field pet).Opacity
        check ($opacity -eq $cards[$i].Portrait.Opacity) "card opacity at $age $skin"
        if([Math]::Abs($age-1) -lt .01){check ($opacity -eq 0) "visible swap $skin"}else{check ($opacity -eq 1) "hands obscured $age $skin"}
        if($i -eq 0 -and $age -eq 1.001){
          $w.UpdateLayout();$room.UpdateLayout()
          foreach($overlay in $active){check (smokeCoverage $overlay) 'opaque smoke covers the torso during swap'}
        }
      }
      check ($rangesSeen.Count -eq 4 -and $owner.TransitionFrames.Length -eq 24) "movement atlas $skin"
      callPet SetSkin @($skin,$true)
      check ((field changeStarted) -eq $bodyStart) 'repeat selection restarted motion'
      check ([object]::ReferenceEquals($active[0],$firstOverlay)) 'repeat selection should be quiet'
      if($i -gt 0){
        check ([object]::ReferenceEquals($cards[$i-1].Portrait.Source,$outfits[$i-1].Frames[12])) 'previous card restored to reading'
      }
    }
    callPet SetInteractionEffects @($false)
    check ((field outfitEffects).Count -eq 0) 'switch clears active overlays'
    check ($null -eq (field changingOutfit)) 'switch clears body motion'
    $cards[0].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
    check ($prefs.skin -eq 'classic' -and (field outfitEffects).Count -eq 0) 'silent outfit change'
    callPet SetInteractionEffects @($true)
    callPet SetSkin @('rain',$true)
    $redirectStart=field changeStarted
    callPet Frame @([double]((field changeStarted)+.55)) | Out-Null
    callPet SetSkin @('garden',$true)
    check ((field visibleOutfit).Id -eq 'classic' -and (field changingOutfit).Id -eq 'garden' -and (field outfitEffects).Count -eq 2 -and (field changeStarted) -eq $redirectStart) 'retarget preserves outgoing gesture and clock'
    callPet Frame @([double]((field changeStarted)+1.01)) | Out-Null
    callPet SetSkin @('snow',$true)
    check ((field visibleOutfit).Id -eq 'snow' -and (field pet).Opacity -eq 0 -and (field changeStarted) -eq $redirectStart -and $cards[7].Portrait.Opacity -eq 1) 'retarget under smoke without flashing'
    callPet SetInteractionEffects @($false)
    check ((field visibleOutfit).Id -eq 'snow' -and (field pet).Opacity -eq 1 -and $cards[8].Portrait.Opacity -eq 1) 'stopping reveals the requested outfit'
    callPet SetInteractionEffects @($true)
    $cards[1].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
    $loop=[Windows.Threading.DispatcherFrame]::new()
    $timeout=[Windows.Threading.DispatcherTimer]::new()
    $timeout.Interval=[TimeSpan]::FromMilliseconds(2800)
    $timeout.add_Tick({$timeout.Stop();$loop.Continue=$false})
    $timeout.Start()
    [Windows.Threading.Dispatcher]::PushFrame($loop)
    check ((field outfitEffects).Count -eq 0) 'smoke and particles cleaned up'
    check ($null -eq (field changingOutfit) -and [object]::ReferenceEquals($cards[1].Portrait.Source,$outfits[1].Frames[12])) 'motion settles and reading preview returns'
    $atlasField=$outfits[0].GetType().GetField('transitionFrames',$f)
    check (@($outfits | Where-Object {$null -ne $atlasField.GetValue($_)}).Count -le 1) 'unused transition atlases released'
    $cards[3].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
    callPet OnGrabStart @([Windows.Point]::new(0,0))
    check ($null -eq (field changingOutfit) -and (field visibleOutfit).Id -eq 'rain') 'drag finishes the selected garment immediately'
    callPet Sleep @($true)
    $cards[9].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
    $sampleTime=(field changeStarted)+.41
    check ((callPet Frame @($sampleTime)) -eq 3) 'sleep pose preserved'
    $previewFrame=[array]::IndexOf($outfits[3].TransitionFrames,$cards[9].Portrait.Source)
    check ($previewFrame -ge 6 -and $previewFrame -lt 12) 'wardrobe preview while pet sleeps'
    callPet Sleep @($false)
    Write-Output 'PASS ten outfit body motions, card sync, interruptions and preview restoration'
    Write-Output 'PASS outfit effects on both surfaces, replacement, toggle and timed cleanup'
    $room.Close()
    $newMoves=@('butterfly','toeTap','bookNod','doubleHop','listen','lookOver','balance','bow')
    $allMoves=$newMoves+@('read','stretch','snack','dance','nap','wave')
    $previous=''
    foreach($round in 1..8){
      $seen=@()
      foreach($slot in 1..14){
        $move=callPet NextIdleMove
        check ($move -in $allMoves -and $move -notin $seen -and $move -ne $previous) "repeat or missing idle $round $move"
        $seen+=$move
        $previous=$move
      }
    }
    foreach($move in $newMoves){
      callPet BeginMove @($move,$true)
      $start=field started
      $duration=(field until)-$start
      $poses=foreach($i in 0..40){
        $time=[double]($start+$duration*$i/41)
        $pose=callPet Frame @($time)
        check ($pose -ge 0 -and $pose -lt 16) "invalid idle pose $move"
        callPet DrawRig @($time,[int]$pose)
        $pose
      }
      check (($poses | Sort-Object -Unique).Count -ge 3) "idle poses $move"
      callPet Frame @([double]($start+$duration+.01)) | Out-Null
      check ((field activity) -eq '' -and !(field idleButterfly).IsVisible) "idle did not end $move"
    }
    callPet SetIdleEnabled @($true)
    callPet StopPlay
    callPet Frame @([double]((field nextIdle)+1)) | Out-Null
    check ((field activity) -in $allMoves -and (field automatic)) 'automatic idle selection'
    callPet BeginMove @('butterfly',$true)
    callPet Frame @([double]((field started)+1)) | Out-Null
    check ((field idleButterfly).IsVisible -and !(field idleButterfly).IsHitTestVisible) 'butterfly visual'
    callPet SetIdleEnabled @($false)
    callPet Frame @([double]((field nextIdle)+2)) | Out-Null
    check ((field activity) -eq '' -and !(field idleButterfly).IsVisible) 'disable idle cancels automatic animation'
    $randomEntry=(field menu).Items | Where-Object Text -eq '随机小动作'
    $randomEntry.PerformClick()
    check ((field activity) -in $allMoves -and !(field automatic)) 'tray manual idle with auto disabled'
    callPet BeginMove @('butterfly',$true)
    callPet SetSkin @('claude',$true)
    check ((field activity) -eq '' -and !(field idleButterfly).IsVisible -and (field changingOutfit).Id -eq 'claude') 'wardrobe interrupts idle'
    callPet StopPlay
    callPet ShowPetMenu
    $menuBody=(field petMenu).Content.Child.Children | Where-Object {$_ -is [Windows.Controls.StackPanel]}
    $buttons=$menuBody.Children | Where-Object {$_ -is [Windows.Controls.Primitives.UniformGrid]} | ForEach-Object Children
    $voiceButton=$buttons | Where-Object {[Windows.Automation.AutomationProperties]::GetAutomationId($_) -eq 'VoiceChat'}
    check ($voiceButton.Content -eq '语音互动' -and $labels -contains '语音互动' -and $labels -contains '语音回复') 'voice menu entries'
    $randomButton=$buttons | Where-Object {[Windows.Automation.AutomationProperties]::GetAutomationId($_) -eq 'RandomIdle'}
    $randomButton.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
    check ((field activity) -in $allMoves -and !(field automatic) -and $null -eq (field petMenu)) 'desktop manual idle'
    Write-Output 'PASS 14 shuffled moves, 8 new animations, interruption, toggle and both manual entries'
    $walkButton=$buttons | Where-Object {[Windows.Automation.AutomationProperties]::GetAutomationId($_) -eq 'Stroll'}
    check ($walkButton.Content -eq '散个步' -and $labels -contains '散个步') 'manual stroll menus'
    $w.Left=80;$w.Top=70
    $walkButton.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
    check ((field walking) -and !$prefs.life) 'stroll must not enable autonomous life'
    $time=[double](field lastTick)
    foreach($i in 1..20){$time+=.02;callPet Frame @($time) | Out-Null}
    check ((field stridePose).Active -and $w.Left -ne 80) 'stroll stalled'
    $stopWalk=callPet StrollAction
    $stopWalk.Invoke()
    $stopWalk.Invoke()
    check (!(field walking) -and $null -eq (field walkOnArrive) -and !(field stridePose).Active) 'stop now'
    $counter=[pscustomobject]@{N=0}
    $next=[Action]{$counter.N++}
    $first=[Action]{$counter.N++;callPet StartWalk @([double]80,[double]70,[double]140,$next)}
    callPet StartWalk @([double]190,[double]100,[double]138,$next)
    callPet CancelLife
    callPet StartWalk @([double]90,[double]75,[double]138,$first)
    foreach($i in 1..180){$time+=.02;callPet Frame @($time) | Out-Null}
    check ($counter.N -eq 2 -and !(field walking) -and $w.Left -eq 80 -and $w.Top -eq 70) 'arrival chain or canceled callback'
    callPet Chat
    callPet HandleVoiceText @('大肥鱼，走两步吧。')
    check ((field walking) -and !(field editor).IsVisible) 'voice stroll'
    callPet SetSize @([int]148)
    check ((field walking) -and $null -ne (field route)) 'resize during stroll'
    callPet Chat
    check (!(field walking) -and $null -eq (field walkOnArrive)) 'chat must stop walk'
    callPet SetSize @([int]204)
    callPet CloseChat
    $prefs.life=$true;$prefs.nestLevel=1;$prefs.nestX=250;$prefs.nestY=410
    $goal=callPet PetHomePosForNest
    $w.Left=$goal.X-45;$w.Top=$goal.Y+12
    callPet CallPetHome
    check ((field walking) -and !(field dockedInNest)) 'did not head for nest'
    for($i=0;$i -lt 150 -and (field walking);$i++){
      $time+=.02
      callPet Frame @($time) | Out-Null
    }
    check ((field dockedInNest) -and (callPet DistToNest) -lt 1 -and !(field walking)) 'nest docking'
    callPet CloseNest
    $prefs.life=$false;$prefs.nestLevel=0
    Write-Output 'PASS ten shoe rigs, manual stroll, interrupt, resize, chained arrivals, voice command and nest docking'
    callPet Chat
    (field input).Text='草稿'
    callPet HandleVoiceText @('跳个舞')
    check ((field input).Text -eq '草稿 跳个舞' -and (field activity) -eq '') 'voice must preserve draft'
    (field input).Clear()
    check (!(callPet TryVoiceCommand @('我不想跳舞'))) 'negated command'
    callPet HandleVoiceText @('大飞鱼，跳个舞吧。')
    check ((field activity) -eq 'dance' -and !(field editor).IsVisible) 'local dance command'
    callPet Chat
    callPet HandleVoiceText @('大肥鱼，换上冬日雪绒！')
    check ($prefs.skin -eq 'snow' -and (field changingOutfit).Id -eq 'snow') 'local outfit command'
    callPet Chat
    callPet SetVoiceReplies @($false)
    callPet PlayVoiceReply @('这句话只显示文字。','gentle')
    check ($null -eq (field voicePlayer) -and !(Get-Content -Raw -Encoding UTF8 $testPath | ConvertFrom-Json).voiceReplies) 'speech disabled and persisted'
    callPet SetVoiceReplies @($true)
    check ($null -eq (field mic)) 'voice menu or command started capture'
    Write-Output 'PASS local voice commands, draft protection, menu and speech preference'
    if($VoicePlayback){
      $previousContext=[Threading.SynchronizationContext]::Current
      [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new())
      try{
        callPet PlayVoiceReply @('爸爸，我在这儿呢！','upbeat')
        $player=field voicePlayer
        $player.IsMuted=$true
        $playLoop=[Windows.Threading.DispatcherFrame]::new()
        $poll=[Windows.Threading.DispatcherTimer]::new()
        $poll.Interval=[TimeSpan]::FromMilliseconds(50)
        $watch=[Diagnostics.Stopwatch]::StartNew()
        $progress=[pscustomobject]@{Played=$false;Ticks=0;Peak=0;State=''}
        $poll.add_Tick({
          $progress.Ticks++
          $progress.Peak=[math]::Max([double]$progress.Peak,$player.Position.TotalMilliseconds)
          if(!$progress.State.EndsWith((field talkBadge).Text)){$progress.State+=' '+(field talkBadge).Text}
          if($player.Position.TotalMilliseconds -gt 100){$progress.Played=$true}
          if($null -eq (field voicePlayer) -or $watch.Elapsed.TotalSeconds -gt 675){
            $poll.Stop()
            $playLoop.Continue=$false
          }
        })
        $poll.Start()
        [Windows.Threading.Dispatcher]::PushFrame($playLoop)
        check ($progress.Played -and $null -eq (field voicePlayer) -and (field talkBadge).Text -eq '✦') "voice synthesis or muted media playback failed $progress / $($watch.Elapsed) / $((field words).Text)"
        Write-Output 'PASS local TTS, muted WPF playback and end cleanup'
      }finally{
        callPet StopVoiceReply
        [Threading.SynchronizationContext]::SetSynchronizationContext($previousContext)
      }
    }
    callPet CloseChat
    callPet ShowPetMenu
    $menuWindow=field petMenu
    $stack=$menuWindow.Content.Child.Children | Where-Object {$_ -is [Windows.Controls.StackPanel]}
    $entry=$stack.Children | Where-Object {$_ -is [Windows.Controls.Primitives.UniformGrid]} | ForEach-Object Children | Where-Object {[Windows.Automation.AutomationProperties]::GetAutomationId($_) -eq 'OpenWardrobe'}
    check ($null -ne $entry) 'missing wardrobe in desktop menu'
    $entry.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
    check ((field wardrobe).IsVisible -and $null -eq (field petMenu)) 'desktop menu opens wardrobe'
    $w.Hide()
    check ($null -eq (field wardrobe)) 'wardrobe closed on hide'
    Write-Output 'PASS both wardrobe entries, single window, preview, wear, persistence and hide'
  }finally{
    if(field wardrobe){(field wardrobe).Close()}
    callPet ClosePetMenu
    $w.Hide()
    $settingsField.SetValue($null,$savedPath)
    [IO.File]::Delete($testPath)
  }
  check ((Get-Content -Encoding UTF8 -Raw '大肥鱼桌宠.code-workspace' | ConvertFrom-Json).tasks.tasks.Count -eq 2) 'workspace tasks'
  Write-Output 'PASS independent springs, settling, disable switch, wardrobe and handoff'
  if(!$SkipASR){
    $py=$env:FATFISH_ASR_PYTHON;if(!$py){$py='python.exe'}
    $b64=& $py -I -B -W ignore -c "import wave,audioop,base64;w=wave.open('hi.wav');d=audioop.ratecv(w.readframes(w.getnframes()),2,1,w.getframerate(),16000,None)[0];print(base64.b64encode(d).decode())"
    if($LASTEXITCODE){throw 'load sample failed'}
    $decode=$t.GetMethod('DecodeVoice',[Reflection.BindingFlags]'NonPublic,Static')
    $result=$decode.Invoke($null,(,[convert]::FromBase64String($b64)))
    check (($result -replace '[^\p{L}]','') -match '爸爸.*在这') "ASR reference mismatch ($result)"
    $recognizer=$exe.GetType('VoiceRecognizer')
    $processField=$recognizer.GetField('worker',$flags)
    $loaded=$processField.GetValue($null)
    $silence=$decode.Invoke($null,(,[byte[]]::new(32000)));check (!$silence) 'silence produced text'
    $second=$decode.Invoke($null,(,[convert]::FromBase64String($b64)))
    check ($second -eq $result -and [object]::ReferenceEquals($loaded,$processField.GetValue($null))) 'ASR worker reuse or turn isolation'
    $recognizer.GetMethod('Release').Invoke($null,@())
    check ($null -eq $processField.GetValue($null)) 'ASR worker release'
    Write-Output "PASS local ASR sample: $result / silence ignored"
    $reply=(@{text=$result;history=@();mood='开心';spoken=$true}|ConvertTo-Json -Compress) | node chat.mjs --test
    check ($LASTEXITCODE -eq 0 -and ($reply|ConvertFrom-Json).speech) 'spoken chat adapter'
    Write-Output 'PASS recognized-text chat adapter (mock model)'
  }
  if($Device){
    $capture=[Activator]::CreateInstance($exe.GetType('MicInput'))
    try{Start-Sleep -Milliseconds 180;$ms=$capture.Poll();check ($ms -gt 0) 'no device frames';Write-Output "PASS microphone opened, $ms ms received and discarded"}
    finally{$capture.Dispose()}
  }
}finally{
  (field tray).Dispose()
}
Write-Output 'PASS'
